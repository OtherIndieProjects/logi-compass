using AAALogistics.Domain.Identification;

namespace AAALogistics.Domain.Tests;

public sealed class StationDevicesTests
{
    [Fact]
    public void Scale_Accepts_Stable_Sics_And_And_And_Rejects_Motion()
    {
        Assert.True(StationDevices.TryParseStableKilograms("S S      1.250 kg", out var sics));
        Assert.Equal(1.250m, sics);
        Assert.True(StationDevices.TryParseStableKilograms("ST,+0001250 g", out var grams));
        Assert.Equal(1.250m, grams);
        Assert.True(StationDevices.TryParseStableKilograms("12,5 kg", out var plain));
        Assert.Equal(12.5m, plain);
        Assert.False(StationDevices.TryParseStableKilograms("S D      1.250 kg", out _));
        Assert.False(StationDevices.TryParseStableKilograms("US,+001.250kg", out _));
        Assert.False(StationDevices.TryParseStableKilograms("12.5 ?", out _));
        Assert.False(StationDevices.TryParseStableKilograms("motion", out _));
        Assert.False(StationDevices.TryParseStableKilograms("0", out _));
        Assert.True(StationDevices.TryParseStableKilograms("1.250kg", out var glued));
        Assert.Equal(1.250m, glued);
        Assert.True(StationDevices.TryParseStableKilograms("2lb", out var pounds));
        Assert.Equal(0.90718474m, pounds);
        Assert.True(StationDevices.TryParseStableKilograms("16oz", out var ounces));
        Assert.Equal(0.45359237m, ounces);
        Assert.True(StationDevices.TryParseStableKilograms("  1.250kg", out var nci));
        Assert.Equal(1.250m, nci);
        Assert.False(StationDevices.TryParseStableKilograms("O  1.250kg", out _));
        Assert.False(StationDevices.TryParseStableKilograms("U1.250kg", out _));
        Assert.False(StationDevices.TryRead("8412345678901", out _));
    }

    [Fact]
    public void Cube_Infrared_And_Rfid_Are_Not_Barcodes()
    {
        Assert.True(StationDevices.TryRead("40 x 30 x 20 cm", out var cube));
        Assert.Equal("Dimensioner", cube.Kind);
        Assert.Equal(40m, cube.LengthCentimetres);
        Assert.Equal(20m, cube.HeightCentimetres);

        Assert.True(StationDevices.TryRead("IR 39.2 F", out var ir));
        Assert.Equal("Infrared", ir.Kind);
        Assert.Equal(4.0m, decimal.Round(ir.Celsius!.Value, 0));

        Assert.True(StationDevices.TryRead("EPC:3074257BF7194E4000001A85", out var rfid));
        Assert.Equal("Rfid", rfid.Kind);
        Assert.Equal("3074257BF7194E4000001A85", rfid.Epc);
    }

    [Fact]
    public void Gs1_Carries_Weight_Size_And_Temperature()
    {
        var parsed = Gs1Identity.Parse("(01)09780306406157(3103)001250(3111)000040(3121)000030(3131)000020(4331)000420");
        Assert.Equal(1.250m, parsed.NetKilograms);
        Assert.Equal(4.0m, parsed.LengthMetres);
        Assert.Equal(3.0m, parsed.WidthMetres);
        Assert.Equal(2.0m, parsed.HeightMetres);
        Assert.Equal(4.20m, parsed.Celsius);
    }
}
