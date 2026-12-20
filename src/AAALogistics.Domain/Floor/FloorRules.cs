using AAALogistics.Domain.Identification;
using AAALogistics.Domain.Warehouse;

namespace AAALogistics.Domain.Floor;

/// <summary>
/// Reglas puras de nave. Logi es el maestro: Productos, Vehículos y Operarios
/// reciben la misma respuesta.
/// </summary>
public static class FloorDepartment
{
    public const string Productos = "productos";
    public const string Vehiculos = "vehiculos";

    public static string? Normalize(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        var text = value.Trim().ToLowerInvariant();
        return text is Productos or Vehiculos ? text : null;
    }

    public static string? Implied(WarehouseSiteKind siteKind, string? explicitDepartment)
    {
        var marked = Normalize(explicitDepartment);
        if (marked is not null)
        {
            return marked;
        }

        return siteKind switch
        {
            WarehouseSiteKind.Campa => Vehiculos,
            WarehouseSiteKind.Almacen => Productos,
            _ => null,
        };
    }

    public static bool VisibleTo(string? userDepartment, WarehouseSiteKind siteKind, string? warehouseDepartment)
    {
        var user = Normalize(userDepartment);
        var place = Implied(siteKind, warehouseDepartment);
        return user is not null && place is not null && user == place;
    }
}

public static class FloorSupplierCheck
{
    public static void EnsureMatch(
        string? masterItemCode,
        string? masterLotCode,
        string? scannedItemCode,
        string? scannedLotCode,
        bool encargadoOverride,
        string? overrideReason)
    {
        if (encargadoOverride)
        {
            if (string.IsNullOrWhiteSpace(overrideReason))
            {
                throw new InvalidOperationException(
                    "El encargado necesita un motivo para aceptar un código de proveedor que no cuadra.");
            }

            return;
        }

        if (!string.IsNullOrWhiteSpace(masterItemCode)
            && !string.Equals(masterItemCode.Trim(), scannedItemCode?.Trim(), StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException(
                "El código de artículo del proveedor no coincide con el maestro.");
        }

        if (!string.IsNullOrWhiteSpace(masterLotCode)
            && !string.Equals(masterLotCode.Trim(), scannedLotCode?.Trim(), StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException(
                "El lote del proveedor no coincide con el maestro.");
        }
    }
}

public static class FloorPlacement
{
    public static bool IsVehiclePlace(WarehouseSiteKind siteKind, string? department) =>
        FloorDepartment.Implied(siteKind, department) == FloorDepartment.Vehiculos;

    /// <summary>
    /// Un vehículo no comparte posición. Los artículos distintos sí.
    /// </summary>
    public static void EnsureDestination(
        bool vehiclePlace,
        Guid incomingMaterialId,
        IEnumerable<Guid> materialsAlreadyThere)
    {
        if (!vehiclePlace)
        {
            return;
        }

        if (materialsAlreadyThere.Any(id => id != incomingMaterialId && id != Guid.Empty))
        {
            throw new InvalidOperationException(
                "Esa posición ya tiene otro vehículo.");
        }
    }
}

public static class FloorProduction
{
    public static void EnsurePart(decimal remaining, decimal good, decimal scrap)
    {
        if (good < 0 || scrap < 0 || good + scrap == 0)
        {
            throw new InvalidOperationException(
                "El parte necesita una cantidad buena o una merma.");
        }

        if (good + scrap > remaining)
        {
            throw new InvalidOperationException(
                "La cantidad buena más la merma supera lo que queda de la orden.");
        }
    }

    public static bool ClosesOrder(decimal remaining, decimal good, decimal scrap) =>
        good + scrap == remaining && remaining > 0;
}

public static class FloorPrep
{
    public static bool CanMarkPrepared(decimal openQuantity, decimal confirmedQuantity) =>
        openQuantity > 0 && confirmedQuantity >= openQuantity;
}

public static class FloorPresenceRules
{
    public static bool SameFloor(string? leftDepartment, string? rightDepartment)
    {
        var left = FloorDepartment.Normalize(leftDepartment);
        var right = FloorDepartment.Normalize(rightDepartment);
        if (left is null || right is null)
        {
            return true;
        }

        return left == right;
    }

    public static bool Visible(string? viewerDepartment, string? workerDepartment, string? workerApp)
    {
        if (!string.Equals(workerApp, "operarios", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        var viewer = FloorDepartment.Normalize(viewerDepartment);
        var worker = FloorDepartment.Normalize(workerDepartment);
        return viewer is not null && viewer == worker;
    }
}

public static class FloorScale
{
    public static bool TryParseStableKilograms(string? line, out decimal kilograms) =>
        StationDevices.TryParseStableKilograms(line, out kilograms);
}

public static class FloorMenu
{
    private static readonly string[] Order =
    [
        "Inicio", "Llegadas", "Recepción", "Movimientos", "Preparación", "Compañeros",
        "Expedición", "CMR", "Albaranes", "Calidad", "Fabricación", "Devoluciones", "Inventario",
        "Cierres", "Transportistas", "Informes", "Aprobaciones", "Facturas",
    ];

    public static IReadOnlyList<string> ForRoles(IEnumerable<string> roles)
    {
        var set = new HashSet<string>(StringComparer.Ordinal);
        foreach (var role in roles)
        {
            foreach (var item in ForRole(role))
            {
                if (item != "Inicio" || ForRole(role).Count > 1)
                {
                    set.Add(item);
                }
            }
        }

        if (set.Count == 0)
        {
            return ["Inicio"];
        }

        set.Add("Inicio");
        return Order.Where(set.Contains).ToArray();
    }

    public static IReadOnlyList<string> ForRole(string role) =>
        role switch
        {
            "Almacen" =>
            [
                "Inicio",
                "Movimientos", "Preparación", "Compañeros",
                "Expedición", "CMR", "Albaranes", "Calidad", "Inventario",
                "Cierres", "Transportistas", "Informes", "Facturas",
            ],
            "Coordinador" =>
            [
                ..ForRole("Encargado"),
                "Cierres", "Transportistas", "Informes", "Aprobaciones",
            ],
            "Encargado" =>
            [
                ..ForRole("Operario"),
                "Llegadas", "Expedición", "CMR", "Albaranes",
                "Calidad", "Fabricación", "Devoluciones", "Inventario",
            ],
            "Operario" =>
            [
                "Inicio", "Recepción", "Movimientos", "Preparación", "Compañeros",
            ],
            "Administrativo" =>
            [
                "Inicio", "Llegadas", "Recepción", "Compañeros",
                "Expedición", "CMR", "Albaranes",
                "Transportistas", "Cierres", "Facturas",
            ],
            _ => ["Inicio"],
        };
}
