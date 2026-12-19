using System.Globalization;
using System.Text.RegularExpressions;

namespace AAALogistics.Domain.Identification;

/// <summary>
/// Línea que deja un puesto de nave: pistola, báscula, cubicador o infrarrojo.
/// La pistola de infrarrojos que solo imprime un código sigue siendo un código.
/// </summary>
public sealed record StationReading(
    string Kind,
    bool Stable,
    decimal? Kilograms,
    decimal? LengthCentimetres,
    decimal? WidthCentimetres,
    decimal? HeightCentimetres,
    decimal? Celsius,
    string? Epc,
    string Detail);

public static class StationDevices
{
    private static readonly Regex MassUnitPattern = new(
        @"([+-]?\d+(?:[.,]\d+)?)\s*(kg|g|lb|lbs|oz)(?![A-Za-z])",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Compiled);
    public static bool TryParseStableKilograms(string? line, out decimal kilograms)
    {
        kilograms = 0;
        return TryRead(line, out var reading)
            && reading.Kind == "Scale"
            && reading.Stable
            && reading.Kilograms is decimal value
            && value > 0
            && (kilograms = value) > 0;
    }

    public static bool TryRead(string? line, out StationReading reading)
    {
        reading = new StationReading("Unknown", false, null, null, null, null, null, null, "");
        if (string.IsNullOrWhiteSpace(line))
        {
            return false;
        }

        var text = line.Trim();
        if (text.Contains('?', StringComparison.Ordinal)
            || text.Contains("unstable", StringComparison.OrdinalIgnoreCase)
            || text.Contains("motion", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        if (TryScale(text, out reading) || TryCube(text, out reading) || TryInfrared(text, out reading) || TryRfid(text, out reading))
        {
            return true;
        }

        return false;
    }

    private static bool TryScale(string text, out StationReading reading)
    {
        reading = new StationReading("Scale", false, null, null, null, null, null, null, "Báscula en movimiento o fuera de rango");
        var sics = Regex.Match(text, @"^S\s+([SDIL+\-])\s*(.*)$", RegexOptions.IgnoreCase);
        if (sics.Success)
        {
            return FinishScale(sics.Groups[1].Value, sics.Groups[2].Value, out reading);
        }

        var and = Regex.Match(text, @"^(ST|US|OL)\s*,\s*(.*)$", RegexOptions.IgnoreCase);
        if (and.Success)
        {
            var mark = and.Groups[1].Value.Equals("ST", StringComparison.OrdinalIgnoreCase) ? "S" : "D";
            return FinishScale(mark, and.Groups[2].Value, out reading);
        }

        var nci = Regex.Match(text, @"^([OU])\s*([+-]?\d.*)$", RegexOptions.IgnoreCase);
        if (nci.Success && HasMassUnit(nci.Groups[2].Value))
        {
            return FinishScale("D", nci.Groups[2].Value, out reading);
        }

        if (!HasMassUnit(text))
        {
            return false;
        }

        return FinishScale("S", text, out reading);
    }

    private static bool FinishScale(string mark, string rest, out StationReading reading)
    {
        var stable = mark.Equals("S", StringComparison.OrdinalIgnoreCase);
        decimal? kilograms = TryMass(rest, out var value) ? value : null;
        if (!stable || kilograms is null)
        {
            reading = new StationReading("Scale", false, kilograms, null, null, null, null, null, "Báscula en movimiento o fuera de rango");
            return true;
        }

        var shown = kilograms.Value.ToString("0.###", CultureInfo.InvariantCulture);
        reading = new StationReading("Scale", true, kilograms, null, null, null, null, null, $"Báscula estable {shown} kg");
        return true;
    }

    private static bool TryCube(string text, out StationReading reading)
    {
        reading = new StationReading("Dimensioner", false, null, null, null, null, null, null, "");
        var axes = Regex.Match(
            text,
            @"L\s*[:=]?\s*(?<l>\d+(?:[.,]\d+)?)\s*(?<lu>mm|cm|m|in)?\s*[,; ]+\s*W\s*[:=]?\s*(?<w>\d+(?:[.,]\d+)?)\s*(?<wu>mm|cm|m|in)?\s*[,; ]+\s*H\s*[:=]?\s*(?<h>\d+(?:[.,]\d+)?)\s*(?<hu>mm|cm|m|in)?",
            RegexOptions.IgnoreCase);
        if (!axes.Success)
        {
            axes = Regex.Match(
                text,
                @"(?<l>\d+(?:[.,]\d+)?)\s*[xX×]\s*(?<w>\d+(?:[.,]\d+)?)\s*[xX×]\s*(?<h>\d+(?:[.,]\d+)?)\s*(?<lu>mm|cm|m|in)?",
                RegexOptions.IgnoreCase);
        }

        if (!axes.Success)
        {
            return false;
        }

        var shared = axes.Groups["lu"].Success ? axes.Groups["lu"].Value : axes.Groups["hu"].Value;
        var length = ToCentimetres(axes.Groups["l"].Value, Unit(axes, "lu", shared));
        var width = ToCentimetres(axes.Groups["w"].Value, Unit(axes, "wu", shared));
        var height = ToCentimetres(axes.Groups["h"].Value, Unit(axes, "hu", shared));
        if (length is null || width is null || height is null)
        {
            return false;
        }

        var detail = $"Cubicaje {Fmt(length)} x {Fmt(width)} x {Fmt(height)} cm";
        reading = new StationReading("Dimensioner", true, null, length, width, height, null, null, detail);
        return true;
    }

    private static bool TryInfrared(string text, out StationReading reading)
    {
        reading = new StationReading("Infrared", false, null, null, null, null, null, null, "");
        var match = Regex.Match(text, @"^(?:IR|TEMP)\s*[:=]?\s*(?<n>-?\d+(?:[.,]\d+)?)\s*(?<u>°?[CF])?$", RegexOptions.IgnoreCase);
        if (!match.Success)
        {
            return false;
        }

        if (!decimal.TryParse(match.Groups["n"].Value.Replace(',', '.'), NumberStyles.Number, CultureInfo.InvariantCulture, out var value))
        {
            return false;
        }

        var unit = match.Groups["u"].Value;
        if (unit.Contains('F', StringComparison.OrdinalIgnoreCase))
        {
            value = (value - 32m) * 5m / 9m;
        }

        var shown = value.ToString("0.#", CultureInfo.InvariantCulture);
        reading = new StationReading("Infrared", true, null, null, null, null, value, null, $"Infrarrojo {shown} °C");
        return true;
    }

    private static bool TryRfid(string text, out StationReading reading)
    {
        reading = new StationReading("Rfid", false, null, null, null, null, null, null, "");
        var match = Regex.Match(text, @"^(?:EPC[:\s]+)?([0-9A-Fa-f]{24})$", RegexOptions.IgnoreCase);
        if (!match.Success)
        {
            return false;
        }

        var epc = match.Groups[1].Value.ToUpperInvariant();
        reading = new StationReading("Rfid", true, null, null, null, null, null, epc, $"RFID {epc}");
        return true;
    }

    private static bool TryMass(string text, out decimal kilograms)
    {
        kilograms = 0;
        var match = MassUnitPattern.Match(text);
        if (!match.Success)
        {
            return false;
        }

        if (!decimal.TryParse(match.Groups[1].Value.Replace(',', '.'), NumberStyles.Number, CultureInfo.InvariantCulture, out var value))
        {
            return false;
        }

        kilograms = match.Groups[2].Value.ToLowerInvariant() switch
        {
            "g" => value / 1000m,
            "lb" or "lbs" => value * 0.45359237m,
            "oz" => value * 0.028349523125m,
            _ => value,
        };
        return kilograms > 0;
    }

    private static bool HasMassUnit(string text) => MassUnitPattern.IsMatch(text);

    private static string Unit(Match match, string name, string shared) =>
        match.Groups[name].Success && match.Groups[name].Value.Length > 0 ? match.Groups[name].Value : shared;

    private static decimal? ToCentimetres(string number, string unit)
    {
        if (!decimal.TryParse(number.Replace(',', '.'), NumberStyles.Number, CultureInfo.InvariantCulture, out var value) || value <= 0)
        {
            return null;
        }

        return unit.ToLowerInvariant() switch
        {
            "mm" => value / 10m,
            "m" => value * 100m,
            "in" => value * 2.54m,
            _ => value,
        };
    }

    private static string Fmt(decimal? value) =>
        (value ?? 0).ToString("0.#", CultureInfo.InvariantCulture);
}
