using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using AAALogistics.Application.Abstractions;
using AAALogistics.Application.Branding;
using AAALogistics.Application.Logistics;
using AAALogistics.Domain.Billing;
using AAALogistics.Domain.Catalog;
using AAALogistics.Domain.Documents;
using AAALogistics.Domain.Identification;
using AAALogistics.Domain.Inventory;
using AAALogistics.Domain.Operations;
using AAALogistics.Domain.Sales;
using AAALogistics.Domain.Warehouse;
using AAALogistics.Infrastructure.Documents;
using AAALogistics.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Hosting;

namespace AAALogistics.Infrastructure.Logistics;

public sealed partial class ExtendedLogisticsService
{
    public async Task<LocationNodeView> CreateLocationAsync(
        CreateLocationNodeCommand command,
        CancellationToken cancellationToken = default)
    {
        await EnsureWarehousesInScopeAsync([command.WarehouseId], cancellationToken);
        var warehouse = await _db.Warehouses.SingleOrDefaultAsync(
            value => value.Id == command.WarehouseId,
            cancellationToken)
            ?? throw new LogisticsException(
                LogisticsErrorKind.NotFound,
                "AAA-WH-0001",
                "El almacén no existe.");
        if (warehouse.DeletedAtUtc is not null || !warehouse.IsActive)
        {
            throw new LogisticsException(
                LogisticsErrorKind.Conflict,
                "AAA-WH-0017",
                "No se pueden crear ubicaciones en un almacén desactivado o eliminado.");
        }
        if (command.ParentId is { } parentId)
        {
            var parent = await _db.LocationNodes.SingleOrDefaultAsync(
                value => value.Id == parentId && value.WarehouseId == command.WarehouseId,
                cancellationToken)
                ?? throw new LogisticsException(
                    LogisticsErrorKind.NotFound,
                    "AAA-WH-0003",
                    "La ubicación padre no existe en este almacén.");
            _ = parent;
        }

        var node = new LocationNode(
            command.WarehouseId,
            command.Code,
            command.Name,
            command.Kind,
            command.ParentId);
        _db.LocationNodes.Add(node);
        await _db.SaveChangesAsync(cancellationToken);
        return ToLocation(node);
    }

    public async Task<LocationNodeView> UpdateLocationAsync(
        UpdateLocationNodeCommand command,
        CancellationToken cancellationToken = default)
    {
        await EnsureWarehousesInScopeAsync([command.WarehouseId], cancellationToken);
        var node = await _db.LocationNodes.SingleOrDefaultAsync(
            value => value.Id == command.LocationId
                && value.WarehouseId == command.WarehouseId,
            cancellationToken)
            ?? throw new LogisticsException(
                LogisticsErrorKind.NotFound,
                "AAA-WH-0004",
                "La ubicación no existe en este almacén.");
        if (node.DeletedAtUtc is not null)
        {
            throw new LogisticsException(
                LogisticsErrorKind.Conflict,
                "AAA-WH-0018",
                "La ubicación está eliminada; no se puede modificar.");
        }

        if ((string.Equals(node.Code, "DEFAULT", StringComparison.OrdinalIgnoreCase)
                || node.Kind == LocationNodeKind.Root)
            && !command.IsActive)
        {
            throw new LogisticsException(
                LogisticsErrorKind.Validation,
                "AAA-WH-0005",
                "La raíz del almacén no se puede desactivar.");
        }

        node.Rename(command.Name);
        if (command.IsActive)
        {
            node.Activate();
        }
        else
        {
            node.Deactivate();
        }

        await _db.SaveChangesAsync(cancellationToken);
        return ToLocation(node);
    }

    public async Task DeleteLocationAsync(
        Guid warehouseId,
        Guid locationId,
        CancellationToken cancellationToken = default)
    {
        await EnsureWarehousesInScopeAsync([warehouseId], cancellationToken);
        var node = await _db.LocationNodes.SingleOrDefaultAsync(
            value => value.Id == locationId && value.WarehouseId == warehouseId,
            cancellationToken)
            ?? throw new LogisticsException(
                LogisticsErrorKind.NotFound,
                "AAA-WH-0004",
                "La ubicación no existe en este almacén.");

        if (node.DeletedAtUtc is not null)
        {
            return;
        }

        // Raíz ≡ almacén: borrar la raíz elimina el almacén completo (si está vacío).
        if (string.Equals(node.Code, "DEFAULT", StringComparison.OrdinalIgnoreCase)
            || node.Kind == LocationNodeKind.Root)
        {
            await _logistics.DeleteWarehouseAsync(warehouseId, cancellationToken);
            return;
        }

        if (await _db.LocationNodes.AnyAsync(
                value => value.ParentId == locationId && value.DeletedAtUtc == null,
                cancellationToken))
        {
            throw new LogisticsException(
                LogisticsErrorKind.Conflict,
                "AAA-WH-0006",
                "No se puede eliminar: tiene ubicaciones hijas. Elimine las hijas primero o borre el almacén.");
        }

        if (await _db.StockBalances.AnyAsync(
                value => value.LocationId == locationId && value.Quantity > 0,
                cancellationToken))
        {
            throw new LogisticsException(
                LogisticsErrorKind.Conflict,
                "AAA-WH-0007",
                "No se puede eliminar: hay stock. Traslade o ajuste a cero, o use Desactivar.");
        }

        if (await _db.PrepPickLines.AnyAsync(
                value => value.SuggestedLocationId == locationId,
                cancellationToken))
        {
            throw new LogisticsException(
                LogisticsErrorKind.Conflict,
                "AAA-WH-0009",
                "No se puede eliminar: está referenciada en picking. Use Desactivar.");
        }

        var emptyBalances = await _db.StockBalances
            .Where(value => value.LocationId == locationId && value.Quantity == 0)
            .ToListAsync(cancellationToken);
        if (emptyBalances.Count > 0)
        {
            _db.StockBalances.RemoveRange(emptyBalances);
        }

        var hasHistory = await _db.StockMovements.AnyAsync(
            value => value.LocationId == locationId,
            cancellationToken);

        if (hasHistory)
        {
            node.MarkDeleted();
        }
        else
        {
            _db.LocationNodes.Remove(node);
        }

        await _db.SaveChangesAsync(cancellationToken);
    }

    public async Task<IReadOnlyCollection<LocationNodeView>> ListLocationsAsync(
        Guid warehouseId,
        CancellationToken cancellationToken = default)
    {
        var scopedWarehouses = await ResolveScopedWarehouseIdsAsync(cancellationToken);
        if (scopedWarehouses is not null && !scopedWarehouses.Contains(warehouseId))
        {
            return [];
        }

        await MigrateDefaultRootAsync(warehouseId, cancellationToken);

        var rows = await _db.LocationNodes.AsNoTracking()
            .Where(value => value.WarehouseId == warehouseId && value.DeletedAtUtc == null)
            .OrderBy(value => value.Code)
            .ToListAsync(cancellationToken);
        return rows.Select(ToLocation).ToArray();
    }

    private async Task MigrateDefaultRootAsync(
        Guid warehouseId,
        CancellationToken cancellationToken)
    {
        var root = await _db.LocationNodes
            .FirstOrDefaultAsync(
                value =>
                    value.WarehouseId == warehouseId
                    && (value.Kind == LocationNodeKind.Root
                        || value.Code == "DEFAULT"),
                cancellationToken);
        if (root is null)
        {
            return;
        }

        var warehouse = await _db.Warehouses
            .AsNoTracking()
            .SingleOrDefaultAsync(value => value.Id == warehouseId, cancellationToken);
        if (warehouse is null)
        {
            return;
        }

        var changed = false;
        if (string.Equals(root.Code, "DEFAULT", StringComparison.OrdinalIgnoreCase))
        {
            var codeTaken = await _db.LocationNodes.AnyAsync(
                value =>
                    value.WarehouseId == warehouseId
                    && value.Id != root.Id
                    && value.Code == warehouse.Code,
                cancellationToken);
            var target = codeTaken
                ? TruncateCode($"R-{warehouse.Code}", 40)
                : warehouse.Code;
            root.Recode(target);
            changed = true;
        }

        if (string.Equals(root.Name, "Ubicación por defecto", StringComparison.OrdinalIgnoreCase))
        {
            root.Rename("Raíz");
            changed = true;
        }

        if (changed)
        {
            await _db.SaveChangesAsync(cancellationToken);
        }
    }

    private static string TruncateCode(string value, int maxLength) =>
        value.Length <= maxLength ? value : value[..maxLength];

}
