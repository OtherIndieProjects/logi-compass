using AAALogistics.Domain.Identification;

namespace AAALogistics.Domain.Tests;

public sealed class Gs1IdentityTests
{
    private const string Ean13 = "9780306406157";

    [Fact]
    public void Isbn_Has_Valid_Check_And_Gtin14()
    {
        Assert.True(Gs1Identity.HasValidCheckDigit(Ean13));
        Assert.Equal("09780306406157", Gs1Identity.TryGtin14(Ean13));
    }

    [Fact]
    public void Rejects_Bad_Check_Digit()
    {
        Assert.False(Gs1Identity.HasValidCheckDigit("9780306406158"));
        Assert.Null(Gs1Identity.TryGtin14("9780306406158"));
    }

    [Fact]
    public void Parses_Ean13_Dun14_And_Sscc()
    {
        var ean = Gs1Identity.Parse(Ean13);
        Assert.Equal(Gs1SymbolKind.Gtin13, ean.Kind);
        Assert.Equal(Ean13, ean.Gtin);
        Assert.Equal("09780306406157", ean.Gtin14);

        var data = "1123456789012";
        var dun = data + Gs1Identity.ComputeCheckDigit(data);
        var parsedDun = Gs1Identity.Parse(dun);
        Assert.Equal(Gs1SymbolKind.Gtin14, parsedDun.Kind);
        Assert.Equal(dun, parsedDun.Gtin14);

        var sscc = Gs1Identity.NewSscc();
        Assert.Equal(18, sscc.Length);
        Assert.True(Gs1Identity.IsSscc(sscc));
        Assert.Equal(Gs1SymbolKind.Sscc, Gs1Identity.Parse(sscc).Kind);
    }

    [Fact]
    public void Parses_Gs1_128_With_Parentheses_And_Group_Separator()
    {
        var text = "(01)09780306406157(10)LOTE1(17)251231(37)12";
        var parsed = Gs1Identity.Parse(text);
        Assert.Equal(Gs1SymbolKind.ElementString, parsed.Kind);
        Assert.Equal("09780306406157", parsed.Gtin14);
        Assert.Equal("LOTE1", parsed.Lot);
        Assert.Equal(new DateOnly(2025, 12, 31), parsed.Expiry);
        Assert.Equal(12m, parsed.Quantity);

        var fnc = "]C10109780306406157" + "\u001d" + "10LOTE1" + "\u001d" + "17251231";
        var compact = Gs1Identity.Parse(fnc);
        Assert.Equal("09780306406157", compact.Gtin14);
        Assert.Equal("LOTE1", compact.Lot);
        Assert.Equal(new DateOnly(2025, 12, 31), compact.Expiry);
    }

    [Fact]
    public void Parses_Digital_Link_And_Builds_One()
    {
        var url = "https://id.gs1.org/01/09780306406157/10/LOTE1?17=251231";
        var parsed = Gs1Identity.Parse(url);
        Assert.Equal(Gs1SymbolKind.DigitalLink, parsed.Kind);
        Assert.Equal("09780306406157", parsed.Gtin14);
        Assert.Equal("LOTE1", parsed.Lot);
        Assert.Equal(new DateOnly(2025, 12, 31), parsed.Expiry);
        Assert.Contains("/01/09780306406157", Gs1Identity.DigitalLink("09780306406157", "LOTE1"), StringComparison.Ordinal);
    }

    [Fact]
    public void Parses_Ai02_Ai422_And_Internal_Ai91()
    {
        var base13 = "0841234567890";
        var gtin14 = base13 + Gs1Identity.ComputeCheckDigit(base13).ToString();
        var parsed = Gs1Identity.Parse($"(02){gtin14}(422)724(91)INT-77");
        Assert.Equal(Gs1SymbolKind.ElementString, parsed.Kind);
        Assert.Equal(gtin14, parsed.ContainedGtin14);
        Assert.Equal("724", parsed.CountryOfOrigin);
        Assert.Contains(parsed.InternalValues, value => value.Ai == "91" && value.Value == "INT-77");
    }

    [Fact]
    public void Expiry_Allows_Day_Zero_As_End_Of_Month()
    {
        var parsed = Gs1Identity.Parse("(01)09780306406157(17)250200");
        Assert.Equal(new DateOnly(2025, 2, 28), parsed.Expiry);
    }

    [Fact]
    public void Plain_And_Empty_Stay_Unresolved()
    {
        Assert.Equal(Gs1SymbolKind.Plain, Gs1Identity.Parse("INTERNO-1").Kind);
        Assert.Equal(Gs1SymbolKind.Unknown, Gs1Identity.Parse("  ").Kind);
        Assert.Equal(Gs1SymbolKind.Plain, Gs1Identity.Parse("12345").Kind);
    }
}
