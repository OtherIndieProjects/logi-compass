using AAALogistics.Domain.Floor;
using AAALogistics.Domain.Identification;
using AAALogistics.Domain.Warehouse;

namespace AAALogistics.Domain.Tests;

public sealed class FloorRulesTests
{
    [Fact]
    public void Second_Vehicle_On_A_Position_Is_Rejected_And_Products_May_Share()
    {
        var first = Guid.NewGuid();
        var second = Guid.NewGuid();
        Assert.Throws<InvalidOperationException>(() =>
            FloorPlacement.EnsureDestination(true, second, [first]));
        FloorPlacement.EnsureDestination(false, second, [first]);
        FloorPlacement.EnsureDestination(true, first, [first]);
    }

    [Fact]
    public void Campa_Is_Vehicles_And_Unknown_Department_Sees_Nothing()
    {
        Assert.True(FloorDepartment.VisibleTo(
            "productos",
            WarehouseSiteKind.Almacen,
            null));
        Assert.True(FloorDepartment.VisibleTo(
            "vehiculos",
            WarehouseSiteKind.Campa,
            null));
        Assert.False(FloorDepartment.VisibleTo(
            "productos",
            WarehouseSiteKind.Campa,
            null));
        Assert.False(FloorDepartment.VisibleTo(
            null,
            WarehouseSiteKind.Almacen,
            null));
        Assert.False(FloorDepartment.VisibleTo(
            "productos",
            WarehouseSiteKind.Nave,
            null));
    }

    [Fact]
    public void Supplier_Code_Must_Match_Unless_Encargado_Writes_A_Reason()
    {
        FloorSupplierCheck.EnsureMatch("ABC", null, "abc", null, false, null);
        Assert.Throws<InvalidOperationException>(() =>
            FloorSupplierCheck.EnsureMatch("ABC", null, "ZZZ", null, false, null));
        Assert.Throws<InvalidOperationException>(() =>
            FloorSupplierCheck.EnsureMatch("ABC", null, "ZZZ", null, true, "  "));
        FloorSupplierCheck.EnsureMatch("ABC", "L1", "ZZZ", "L9", true, "proveedor cambió el lote");
    }

    [Fact]
    public void Short_Pick_Cannot_Mark_Prepared()
    {
        Assert.False(FloorPrep.CanMarkPrepared(10, 9));
        Assert.True(FloorPrep.CanMarkPrepared(10, 10));
        Assert.False(FloorPrep.CanMarkPrepared(0, 0));
    }

    [Fact]
    public void Production_Part_Cannot_Exceed_The_Order_And_Closes_When_Covered()
    {
        Assert.Throws<InvalidOperationException>(() => FloorProduction.EnsurePart(5, 4, 2));
        FloorProduction.EnsurePart(5, 3, 2);
        Assert.True(FloorProduction.ClosesOrder(5, 3, 2));
        Assert.False(FloorProduction.ClosesOrder(5, 2, 1));
    }

    [Fact]
    public void Cross_Department_Direct_Message_Is_Rejected_When_Both_Are_Known()
    {
        Assert.False(FloorPresenceRules.SameFloor("productos", "vehiculos"));
        Assert.True(FloorPresenceRules.SameFloor("productos", "Productos"));
        Assert.True(FloorPresenceRules.SameFloor(null, "vehiculos"));
        Assert.True(FloorPresenceRules.Visible("productos", "productos", "operarios"));
        Assert.False(FloorPresenceRules.Visible("productos", "vehiculos", "operarios"));
        Assert.False(FloorPresenceRules.Visible("productos", "productos", "productos"));
    }

    [Fact]
    public void Scale_Accepts_Stable_Kilograms_Only()
    {
        Assert.True(FloorScale.TryParseStableKilograms("12,5 kg", out var kilograms));
        Assert.Equal(12.5m, kilograms);
        Assert.False(FloorScale.TryParseStableKilograms("12.5 ?", out _));
        Assert.False(FloorScale.TryParseStableKilograms("motion", out _));
        Assert.False(FloorScale.TryParseStableKilograms("0", out _));
    }

    [Fact]
    public void Menus_Stay_Separated_By_Role()
    {
        Assert.DoesNotContain("Expedición", FloorMenu.ForRole("Operario"));
        Assert.Contains("Fabricación", FloorMenu.ForRole("Encargado"));
        Assert.DoesNotContain("Aprobaciones", FloorMenu.ForRole("Encargado"));
        Assert.Contains("Aprobaciones", FloorMenu.ForRole("Coordinador"));
        Assert.Contains("Cierres", FloorMenu.ForRole("Almacen"));
        Assert.Contains("Facturas", FloorMenu.ForRole("Almacen"));
        Assert.Contains("Movimientos", FloorMenu.ForRole("Almacen"));
        Assert.Contains("Expedición", FloorMenu.ForRole("Almacen"));
        Assert.DoesNotContain("Recepción", FloorMenu.ForRole("Almacen"));
        Assert.DoesNotContain("Llegadas", FloorMenu.ForRole("Almacen"));
        Assert.DoesNotContain("Fabricación", FloorMenu.ForRole("Almacen"));
        Assert.DoesNotContain("Devoluciones", FloorMenu.ForRole("Almacen"));
        Assert.DoesNotContain("Aprobaciones", FloorMenu.ForRole("Almacen"));
        Assert.DoesNotContain("Facturas", FloorMenu.ForRole("Coordinador"));
        Assert.Contains("CMR", FloorMenu.ForRole("Encargado"));
        Assert.Contains("Albaranes", FloorMenu.ForRole("Encargado"));
        Assert.Contains("Llegadas", FloorMenu.ForRole("Encargado"));
        Assert.Equal(["Inicio"], FloorMenu.ForRole("Ventas"));

        var office = FloorMenu.ForRole("Administrativo");
        Assert.Contains("Llegadas", office);
        Assert.Contains("Recepción", office);
        Assert.Contains("Expedición", office);
        Assert.Contains("CMR", office);
        Assert.Contains("Albaranes", office);
        Assert.Contains("Transportistas", office);
        Assert.Contains("Cierres", office);
        Assert.Contains("Facturas", office);
        Assert.DoesNotContain("Fabricación", office);
        Assert.DoesNotContain("Aprobaciones", office);
        Assert.DoesNotContain("Inventario", office);

        var mixed = FloorMenu.ForRoles(["Operario", "Administrativo"]);
        Assert.Contains("Recepción", mixed);
        Assert.Contains("Facturas", mixed);
        Assert.Contains("Movimientos", mixed);
        Assert.DoesNotContain("Fabricación", mixed);
    }

    [Fact]
    public void Gs1_Net_Weight_Uses_The_Decimal_Digit()
    {
        var parsed = Gs1Identity.Parse("(3102)012340");
        Assert.Equal(123.40m, parsed.NetKilograms);
    }
}
