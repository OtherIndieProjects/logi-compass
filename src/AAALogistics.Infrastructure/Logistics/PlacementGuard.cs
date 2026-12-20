using AAALogistics.Application.Logistics;
using AAALogistics.Domain.Handling;
using AAALogistics.Domain.Inventory;
using AAALogistics.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace AAALogistics.Infrastructure.Logistics;

internal static class PlacementGuard
{
    public static async Task EnsureAsync(
        ApplicationDbContext db,
        Guid materialId,
        Guid warehouseId,
        Guid destinationLocationId,
        decimal quantity,
        DateTimeOffset utc,
        CancellationToken cancellationToken)
    {
        var material = await db.MaterialHandlings.AsNoTracking()
            .SingleOrDefaultAsync(row => row.MaterialId == materialId, cancellationToken);
        var place = await db.LocationHandlings.AsNoTracking()
            .SingleOrDefaultAsync(row => row.LocationId == destinationLocationId, cancellationToken);
        if (material is null && place is null)
        {
            return;
        }

        if (material?.TempClass is not null && place?.TempClass is not null && material.TempClass != place.TempClass)
        {
            throw new LogisticsException(
                LogisticsErrorKind.Validation,
                "AAA-PLACE-0001",
                "La zona de temperatura del hueco no coincide con el producto.");
        }

        if (material?.HasAllergen == true && place?.AllergenFree == true)
        {
            throw new LogisticsException(
                LogisticsErrorKind.Validation,
                "AAA-PLACE-0002",
                "Un producto con alérgeno no entra en un hueco sin alérgeno.");
        }

        if (material?.StorageClass is string own && place?.StorageClass is string zone)
        {
            var (join, condition) = StorageCompatibility.Decide(own, zone);
            if (join == StorageJoin.Forbid || (join == StorageJoin.Restricted && condition is int number && !place.AllowsCondition(number)))
            {
                throw new LogisticsException(
                    LogisticsErrorKind.Validation,
                    "AAA-PLACE-0003",
                    "La clase de almacenamiento no puede estar en esa zona.");
            }
        }

        var parentId = await db.LocationNodes.AsNoTracking()
            .Where(row => row.Id == destinationLocationId)
            .Select(row => row.ParentId)
            .SingleAsync(cancellationToken);
        var siblingIds = await db.LocationNodes.AsNoTracking()
            .Where(row => row.WarehouseId == warehouseId && (row.Id == destinationLocationId || (parentId != null && row.ParentId == parentId)))
            .Select(row => row.Id)
            .ToListAsync(cancellationToken);
        if (material?.StorageClass is string storage)
        {
            var neighborClasses = await (
                from balance in db.StockBalances.AsNoTracking()
                join handling in db.MaterialHandlings.AsNoTracking() on balance.MaterialId equals handling.MaterialId
                where siblingIds.Contains(balance.LocationId) && balance.Quantity > 0 && handling.StorageClass != null
                select handling.StorageClass!).Distinct().ToListAsync(cancellationToken);
            foreach (var neighbor in neighborClasses)
            {
                var (join, condition) = StorageCompatibility.Decide(storage, neighbor);
                if (join == StorageJoin.Forbid || (join == StorageJoin.Restricted && condition is int number && place?.AllowsCondition(number) != true))
                {
                    throw new LogisticsException(
                        LogisticsErrorKind.Validation,
                        "AAA-PLACE-0004",
                        "Hay producto incompatible en la misma zona.");
                }
            }

            if (place?.MaxQuantity is decimal max)
            {
                var stored = await (
                    from balance in db.StockBalances.AsNoTracking()
                    join handling in db.MaterialHandlings.AsNoTracking() on balance.MaterialId equals handling.MaterialId
                    where siblingIds.Contains(balance.LocationId) && handling.StorageClass == storage
                    select balance.Quantity).SumAsync(cancellationToken);
                if (stored + quantity > max)
                {
                    throw new LogisticsException(
                        LogisticsErrorKind.Validation,
                        "AAA-PLACE-0005",
                        "La zona supera la cantidad máxima de esa clase.");
                }
            }
        }
    }

    public static async Task<bool> DwellExceededAsync(
        ApplicationDbContext db,
        Guid materialId,
        Guid lotId,
        Guid warehouseId,
        Guid destinationLocationId,
        DateTimeOffset utc,
        CancellationToken cancellationToken)
    {
        var material = await db.MaterialHandlings.AsNoTracking()
            .SingleOrDefaultAsync(row => row.MaterialId == materialId, cancellationToken);
        var place = await db.LocationHandlings.AsNoTracking()
            .SingleOrDefaultAsync(row => row.LocationId == destinationLocationId, cancellationToken);
        var minutes = material?.MaxMinutesOut ?? place?.MaxDwellMinutes;
        if (minutes is null)
        {
            return false;
        }

        var receipt = await db.StockMovements.AsNoTracking()
            .Where(row =>
                row.MaterialId == materialId
                && row.WarehouseId == warehouseId
                && row.LotId == lotId
                && row.Type == StockMovementType.Receipt)
            .OrderBy(row => row.PostedUtc)
            .Select(row => (DateTimeOffset?)row.PostedUtc)
            .FirstOrDefaultAsync(cancellationToken);
        return receipt is DateTimeOffset started && utc - started > TimeSpan.FromMinutes(minutes.Value);
    }
}
