using System.Globalization;

namespace AAALogistics.Domain.Identification;

public enum Gs1SymbolKind
{
    Unknown,
    Gtin8,
    Gtin12,
    Gtin13,
    Gtin14,
    Sscc,
    ElementString,
    DigitalLink,
    Plain,
}

public sealed record Gs1InternalValue(string Ai, string Value);

public sealed record Gs1Parse(
    string Raw,
    Gs1SymbolKind Kind,
    string? Gtin,
    string? Gtin14,
    string? Sscc,
    string? Lot,
    DateOnly? ProductionDate,
    DateOnly? BestBefore,
    DateOnly? Expiry,
    string? Serial,
    decimal? Quantity,
    string? AdditionalId,
    string? CountryOfOrigin,
    string? ContainedGtin14,
    IReadOnlyList<Gs1InternalValue> InternalValues,
    decimal? NetKilograms = null,
    decimal? LengthMetres = null,
    decimal? WidthMetres = null,
    decimal? HeightMetres = null,
    decimal? GrossKilograms = null,
    decimal? Celsius = null)
{
    public static Gs1Parse Unknown(string raw) =>
        new(raw, Gs1SymbolKind.Unknown, null, null, null, null, null, null, null, null, null, null, null, null, []);
}

/// <summary>
/// Interpreta el texto que entrega un escáner: GTIN, SSCC, GS1-128 y GS1 Digital Link.
/// </summary>
public static class Gs1Identity
{
    private const char GroupSeparator = '\u001d';

    private static readonly (string Ai, int? Fixed, int Max)[] Specs =
    [
        ("00", 18, 18),
        ("01", 14, 14),
        ("02", 14, 14),
        ("422", 3, 3),
        ("240", null, 30),
        ("241", null, 30),
        ("10", null, 20),
        ("11", 6, 6),
        ("15", 6, 6),
        ("17", 6, 6),
        ("21", null, 20),
        ("3100", 6, 6),
        ("3101", 6, 6),
        ("3102", 6, 6),
        ("3103", 6, 6),
        ("3104", 6, 6),
        ("3105", 6, 6),
        ("3110", 6, 6),
        ("3111", 6, 6),
        ("3112", 6, 6),
        ("3113", 6, 6),
        ("3114", 6, 6),
        ("3115", 6, 6),
        ("3120", 6, 6),
        ("3121", 6, 6),
        ("3122", 6, 6),
        ("3123", 6, 6),
        ("3124", 6, 6),
        ("3125", 6, 6),
        ("3130", 6, 6),
        ("3131", 6, 6),
        ("3132", 6, 6),
        ("3133", 6, 6),
        ("3134", 6, 6),
        ("3135", 6, 6),
        ("3300", 6, 6),
        ("3301", 6, 6),
        ("3302", 6, 6),
        ("3303", 6, 6),
        ("3304", 6, 6),
        ("3305", 6, 6),
        ("4331", 6, 6),
        ("30", null, 8),
        ("37", null, 8),
        ("91", null, 90),
        ("92", null, 90),
        ("93", null, 90),
        ("94", null, 90),
        ("95", null, 90),
        ("96", null, 90),
        ("97", null, 90),
        ("98", null, 90),
        ("99", null, 90),
    ];

    public static int ComputeCheckDigit(string dataWithoutCheck)
    {
        if (string.IsNullOrEmpty(dataWithoutCheck) || dataWithoutCheck.Any(ch => !char.IsDigit(ch)))
        {
            throw new ArgumentException("El dato del dígito de control debe ser numérico.", nameof(dataWithoutCheck));
        }

        var sum = 0;
        var timesThree = true;
        for (var i = dataWithoutCheck.Length - 1; i >= 0; i--)
        {
            sum += (dataWithoutCheck[i] - '0') * (timesThree ? 3 : 1);
            timesThree = !timesThree;
        }

        return (10 - (sum % 10)) % 10;
    }

    public static bool HasValidCheckDigit(string digits) =>
        digits.Length >= 2
        && digits.All(char.IsDigit)
        && digits[^1] - '0' == ComputeCheckDigit(digits[..^1]);

    public static string? TryGtin14(string digits)
    {
        if (digits.Length is not (8 or 12 or 13 or 14) || !HasValidCheckDigit(digits))
        {
            return null;
        }

        return digits.PadLeft(14, '0');
    }

    public static bool IsSscc(string digits) => digits.Length == 18 && HasValidCheckDigit(digits);

    public static string NewSscc()
    {
        var ticks = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds().ToString(CultureInfo.InvariantCulture);
        var rand = Random.Shared.Next(0, 1_000_000).ToString("D6", CultureInfo.InvariantCulture);
        var tail = ticks + rand;
        var sixteen = tail.Length >= 16 ? tail[^16..] : tail.PadLeft(16, '0');
        var body = "0" + sixteen;
        return body + ComputeCheckDigit(body).ToString(CultureInfo.InvariantCulture);
    }

    public static string DigitalLink(string gtin14, string? lot = null, DateOnly? expiry = null)
    {
        var gtin = TryGtin14(gtin14) ?? throw new ArgumentException("El GTIN-14 no es válido.", nameof(gtin14));
        var path = $"https://id.gs1.org/01/{gtin}";
        if (!string.IsNullOrWhiteSpace(lot))
        {
            path += "/10/" + Uri.EscapeDataString(lot.Trim());
        }

        if (expiry is DateOnly date)
        {
            path += "/17/" + date.ToString("yyMMdd", CultureInfo.InvariantCulture);
        }

        return path;
    }

    public static Gs1Parse Parse(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            return Gs1Parse.Unknown(raw ?? string.Empty);
        }

        var text = raw.Trim();
        if (text.Contains("://", StringComparison.Ordinal))
        {
            return ParseDigitalLink(text);
        }

        text = StripAimPrefix(text);
        if (text.Contains('(', StringComparison.Ordinal))
        {
            return FromElements(raw.Trim(), ParseParentheses(text), Gs1SymbolKind.ElementString);
        }

        if (text.Contains(GroupSeparator) || LooksLikeElementString(text))
        {
            return FromElements(raw.Trim(), ParseElementString(text), Gs1SymbolKind.ElementString);
        }

        if (text.All(char.IsDigit))
        {
            var gtin14 = TryGtin14(text);
            if (gtin14 is not null)
            {
                return FromElements(
                    raw.Trim(),
                    new Dictionary<string, string>(StringComparer.Ordinal) { ["01"] = gtin14 },
                    KindForLength(text.Length));
            }

            if (IsSscc(text))
            {
                return FromElements(
                    raw.Trim(),
                    new Dictionary<string, string>(StringComparer.Ordinal) { ["00"] = text },
                    Gs1SymbolKind.Sscc);
            }
        }

        return new Gs1Parse(
            raw.Trim(), Gs1SymbolKind.Plain, null, null, null, null, null, null, null, null, null, null, null, null, []);
    }

    private static Gs1SymbolKind KindForLength(int length) => length switch
    {
        8 => Gs1SymbolKind.Gtin8,
        12 => Gs1SymbolKind.Gtin12,
        13 => Gs1SymbolKind.Gtin13,
        14 => Gs1SymbolKind.Gtin14,
        _ => Gs1SymbolKind.Unknown,
    };

    private static bool LooksLikeElementString(string text) =>
        text.Length > 16
        && text.All(ch => char.IsDigit(ch) || ch == GroupSeparator)
        && Specs.Any(spec => text.StartsWith(spec.Ai, StringComparison.Ordinal));

    private static string StripAimPrefix(string text) =>
        text.Length >= 3 && text[0] == ']' && char.IsLetter(text[1]) && char.IsDigit(text[2])
            ? text[3..]
            : text;

    private static Gs1Parse ParseDigitalLink(string text)
    {
        if (!Uri.TryCreate(text, UriKind.Absolute, out var uri))
        {
            return Gs1Parse.Unknown(text);
        }

        var elements = new Dictionary<string, string>(StringComparer.Ordinal);
        var segments = uri.AbsolutePath.Split('/', StringSplitOptions.RemoveEmptyEntries);
        for (var i = 0; i + 1 < segments.Length; i += 2)
        {
            var ai = Uri.UnescapeDataString(segments[i]);
            var value = Uri.UnescapeDataString(segments[i + 1]);
            if (Specs.Any(spec => spec.Ai == ai))
            {
                elements[ai] = value;
            }
        }

        var query = uri.Query.TrimStart('?');
        if (query.Length > 0)
        {
            foreach (var pair in query.Split('&', StringSplitOptions.RemoveEmptyEntries))
            {
                var eq = pair.IndexOf('=');
                if (eq <= 0)
                {
                    continue;
                }

                var ai = Uri.UnescapeDataString(pair[..eq]);
                var value = Uri.UnescapeDataString(pair[(eq + 1)..]);
                if (Specs.Any(spec => spec.Ai == ai))
                {
                    elements[ai] = value;
                }
            }
        }

        if (elements.TryGetValue("01", out var gtin))
        {
            var normalized = TryGtin14(new string(gtin.Where(char.IsDigit).ToArray()));
            if (normalized is not null)
            {
                elements["01"] = normalized;
            }
        }

        return FromElements(text, elements, Gs1SymbolKind.DigitalLink);
    }

    private static Dictionary<string, string> ParseParentheses(string text)
    {
        var elements = new Dictionary<string, string>(StringComparer.Ordinal);
        var index = 0;
        while (index < text.Length)
        {
            if (text[index] != '(')
            {
                index++;
                continue;
            }

            var close = text.IndexOf(')', index + 1);
            if (close < 0)
            {
                break;
            }

            var ai = text[(index + 1)..close];
            var next = text.IndexOf('(', close + 1);
            var value = (next < 0 ? text[(close + 1)..] : text[(close + 1)..next]).Trim().Trim(GroupSeparator);
            if (Specs.Any(spec => spec.Ai == ai) && value.Length > 0)
            {
                elements[ai] = value;
            }

            index = next < 0 ? text.Length : next;
        }

        return elements;
    }

    private static Dictionary<string, string> ParseElementString(string text)
    {
        var elements = new Dictionary<string, string>(StringComparer.Ordinal);
        var index = 0;
        while (index < text.Length)
        {
            if (text[index] == GroupSeparator)
            {
                index++;
                continue;
            }

            (string Ai, int? Fixed, int Max)? spec = null;
            foreach (var candidate in Specs.OrderByDescending(item => item.Ai.Length))
            {
                if (text.AsSpan(index).StartsWith(candidate.Ai))
                {
                    spec = candidate;
                    break;
                }
            }

            if (spec is null)
            {
                break;
            }

            index += spec.Value.Ai.Length;
            if (spec.Value.Fixed is int fixedLength)
            {
                if (index + fixedLength > text.Length)
                {
                    break;
                }

                elements[spec.Value.Ai] = text.Substring(index, fixedLength);
                index += fixedLength;
                continue;
            }

            var end = text.IndexOf(GroupSeparator, index);
            if (end < 0)
            {
                end = text.Length;
            }

            var take = Math.Min(spec.Value.Max, end - index);
            if (take <= 0)
            {
                break;
            }

            elements[spec.Value.Ai] = text.Substring(index, take);
            index += take;
        }

        return elements;
    }

    private static Gs1Parse FromElements(
        string raw,
        IReadOnlyDictionary<string, string> elements,
        Gs1SymbolKind kind)
    {
        string? gtin = null;
        string? gtin14 = null;
        if (elements.TryGetValue("01", out var gtinValue))
        {
            var digits = new string(gtinValue.Where(char.IsDigit).ToArray());
            gtin14 = TryGtin14(digits);
            gtin = HumanGtin(gtin14, kind);
        }

        string? sscc = null;
        if (elements.TryGetValue("00", out var ssccValue))
        {
            var digits = new string(ssccValue.Where(char.IsDigit).ToArray());
            if (IsSscc(digits))
            {
                sscc = digits;
            }
        }

        decimal? quantity = null;
        if (elements.TryGetValue("37", out var count37)
            && decimal.TryParse(count37, NumberStyles.None, CultureInfo.InvariantCulture, out var parsed37))
        {
            quantity = parsed37;
        }
        else if (elements.TryGetValue("30", out var count30)
            && decimal.TryParse(count30, NumberStyles.None, CultureInfo.InvariantCulture, out var parsed30))
        {
            quantity = parsed30;
        }

        var internals = elements
            .Where(pair => pair.Key.Length == 2 && pair.Key[0] == '9')
            .Select(pair => new Gs1InternalValue(pair.Key, pair.Value))
            .ToArray();

        return new Gs1Parse(
            raw,
            kind,
            gtin,
            gtin14,
            sscc,
            elements.GetValueOrDefault("10"),
            ParseDate(elements.GetValueOrDefault("11")),
            ParseDate(elements.GetValueOrDefault("15")),
            ParseDate(elements.GetValueOrDefault("17")),
            elements.GetValueOrDefault("21"),
            quantity,
            elements.GetValueOrDefault("240") ?? elements.GetValueOrDefault("241"),
            elements.GetValueOrDefault("422"),
            elements.TryGetValue("02", out var contained)
                ? TryGtin14(new string(contained.Where(char.IsDigit).ToArray()))
                : null,
            internals,
            ParseMeasure(elements, "310"),
            ParseMeasure(elements, "311"),
            ParseMeasure(elements, "312"),
            ParseMeasure(elements, "313"),
            ParseMeasure(elements, "330"),
            ParseCelsius(elements));
    }

    private static decimal? ParseMeasure(IReadOnlyDictionary<string, string> elements, string prefix)
    {
        for (var places = 0; places <= 5; places++)
        {
            if (!elements.TryGetValue(prefix + places.ToString(CultureInfo.InvariantCulture), out var raw))
            {
                continue;
            }

            if (int.TryParse(raw, NumberStyles.None, CultureInfo.InvariantCulture, out var units))
            {
                return units / (decimal)Math.Pow(10, places);
            }
        }

        return null;
    }

    private static decimal? ParseCelsius(IReadOnlyDictionary<string, string> elements)
    {
        if (!elements.TryGetValue("4331", out var raw)
            || !int.TryParse(raw, NumberStyles.None, CultureInfo.InvariantCulture, out var units))
        {
            return null;
        }

        return units / 100m;
    }

    private static string? HumanGtin(string? gtin14, Gs1SymbolKind kind)
    {
        if (gtin14 is null)
        {
            return null;
        }

        var length = kind switch
        {
            Gs1SymbolKind.Gtin8 => 8,
            Gs1SymbolKind.Gtin12 => 12,
            Gs1SymbolKind.Gtin13 => 13,
            Gs1SymbolKind.Gtin14 => 14,
            _ => 0,
        };
        if (length == 0)
        {
            var trimmed = gtin14.TrimStart('0');
            return trimmed.Length is 8 or 12 or 13 or 14 && HasValidCheckDigit(trimmed) ? trimmed : gtin14;
        }

        return gtin14[^length..];
    }

    private static DateOnly? ParseDate(string? yymmdd)
    {
        if (yymmdd is null || yymmdd.Length != 6 || yymmdd.Any(ch => !char.IsDigit(ch)))
        {
            return null;
        }

        var yearTwo = int.Parse(yymmdd[..2], CultureInfo.InvariantCulture);
        var month = int.Parse(yymmdd[2..4], CultureInfo.InvariantCulture);
        var day = int.Parse(yymmdd[4..6], CultureInfo.InvariantCulture);
        if (month is < 1 or > 12)
        {
            return null;
        }

        var year = yearTwo >= 50 ? 1900 + yearTwo : 2000 + yearTwo;
        var last = DateTime.DaysInMonth(year, month);
        if (day == 0)
        {
            day = last;
        }

        if (day > last)
        {
            return null;
        }

        return new DateOnly(year, month, day);
    }
}
