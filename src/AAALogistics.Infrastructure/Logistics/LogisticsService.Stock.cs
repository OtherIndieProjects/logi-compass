using System.Globalization;
using AAALogistics.Application.Abstractions;
using AAALogistics.Application.Logistics;
using AAALogistics.Domain.Catalog;
using AAALogistics.Domain.Inventory;
using AAALogistics.Domain.Security;
using AAALogistics.Domain.Purchasing;
using AAALogistics.Domain.Sales;
using AAALogistics.Domain.Warehouse;
using AAALogistics.Infrastructure.Configuration;
using AAALogistics.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace AAALogistics.Infrastructure.Logistics;

public sealed partial class LogisticsService
{
    public async Task<AtpView> GetAtpAsync(
        Guid materialId,
        Guid warehouseId,
        CancellationToken cancellationToken = default)
    {
        if (materialId == Guid.Empty || warehouseId == Guid.Empty)
        {
            throw Validation(
                "AAA-ATP-0001",
                "El material y el almacén son obligatorios.");
        }

        return await ReadWithRlsAsync(
            async ct =>
            {
                await EnsureWarehousesInScopeAsync([warehouseId], ct);
                var onHand = await _dbContext.StockBalances
                    .AsNoTracking()
                    .Where(value =>
                        value.MaterialId == materialId
                        && value.WarehouseId == warehouseId
                        && value.Status == StockStatus.Available
                        && value.OwnerCustomerId == Guid.Empty)
                    .SumAsync(value => value.Quantity, ct);
                var reserved = await _dbContext.StockReservations
                    .AsNoTracking()
                    .Where(value =>
                        value.IsActive
                        && value.MaterialId == materialId
                        && value.WarehouseId == warehouseId)
                    .SumAsync(
                        value => value.Quantity - value.ConsumedQuantity,
                        ct);
                return new AtpView(
                    materialId,
                    warehouseId,
                    Math.Max(0m, onHand - reserved));
            },
            cancellationToken);
    }

    public Task<IReadOnlyCollection<StockView>> GetStockAsync(
        CancellationToken cancellationToken = default) =>
        ReadStockAsync(null, cancellationToken);

    public Task<IReadOnlyCollection<StockView>> GetStockAsync(
        Guid warehouseId,
        CancellationToken cancellationToken = default) =>
        ReadStockAsync(warehouseId, cancellationToken);

    private async Task<IReadOnlyCollection<StockView>> ReadStockAsync(
        Guid? warehouseId,
        CancellationToken cancellationToken)
    {
        return await ReadWithRlsAsync(
            async ct =>
            {
                if (warehouseId is Guid requested && requested != Guid.Empty)
                {
                    await EnsureWarehouseInScopeAsync(requested, ct);
                }

                var scopedWarehouses = await ResolveScopedWarehouseIdsAsync(ct);
                if (scopedWarehouses is { Count: 0 })
                {
                    return [];
                }

                var balances = _dbContext.StockBalances.AsNoTracking().AsQueryable();
                if (warehouseId is Guid only && only != Guid.Empty)
                {
                    balances = balances.Where(value => value.WarehouseId == only);
                }
                else if (scopedWarehouses is not null)
                {
                    balances = balances.Where(value => scopedWarehouses.Contains(value.WarehouseId));
                }

                IReadOnlyCollection<StockView> rows = await (
                    from balance in balances
                    join material in _dbContext.Materials.AsNoTracking()
                        on balance.MaterialId equals material.Id
                    join warehouse in _dbContext.Warehouses.AsNoTracking()
                        on balance.WarehouseId equals warehouse.Id
                    join location in _dbContext.LocationNodes.AsNoTracking()
                        on balance.LocationId equals location.Id into locations
                    from location in locations.DefaultIfEmpty()
                    orderby material.Code, warehouse.Code, location.Code
                    select new StockView(
                        balance.MaterialId,
                        material.Code,
                        balance.WarehouseId,
                        warehouse.Code,
                        balance.Quantity,
                        balance.MinQuantity,
                        balance.LocationId,
                        location != null ? location.Code : null,
                        balance.LotId,
                        balance.Status.ToString()))
                    .ToListAsync(ct);
                return rows;
            },
            cancellationToken);
    }

    private bool CallerIsAdmin() =>
        _requestContext.Roles.Any(role =>
            string.Equals(role, AppRoles.Admin, StringComparison.Ordinal));

    private async Task<HashSet<Guid>?> ResolveScopedWarehouseIdsAsync(
        CancellationToken cancellationToken)
    {
        // Customer is never unrestricted, including when the caller is also admin.
        if (_requestContext.CustomerId is not null)
        {
            var fulfillmentId = await ResolvePortalFulfillmentWarehouseIdAsync(
                cancellationToken);
            return fulfillmentId is Guid id
                ? new HashSet<Guid> { id }
                : new HashSet<Guid>();
        }

        // Admin / CLI: sin filtro de planta.
        if (CallerIsAdmin() || _requestContext.UserId is not Guid userId)
        {
            return null;
        }

        var ctx = await _dbContext.UserOrgContexts.AsNoTracking()
            .SingleOrDefaultAsync(value => value.UserId == userId, cancellationToken);
        // No org row, or neither plant nor company: deny (empty scope).
        if (ctx is null || (ctx.PlantId is null && ctx.CompanyId is null))
        {
            return [];
        }

        IQueryable<Domain.Studio.PlantWarehouse> query = _dbContext.PlantWarehouses.AsNoTracking();
        if (ctx.PlantId is Guid plantId)
        {
            query = query.Where(value => value.PlantId == plantId);
        }
        else if (ctx.CompanyId is Guid companyId)
        {
            var plantIds = _dbContext.Plants.AsNoTracking()
                .Where(value => value.CompanyId == companyId)
                .Select(value => value.Id);
            query = query.Where(value => plantIds.Contains(value.PlantId));
        }

        var ids = await query.Select(value => value.WarehouseId).Distinct().ToListAsync(cancellationToken);
        return ids.ToHashSet();
    }

    public async Task EnsureWarehouseInScopeAsync(
        Guid warehouseId,
        CancellationToken cancellationToken = default)
    {
        if (warehouseId == Guid.Empty)
        {
            throw Validation(
                "AAA-SCOPE-0002",
                "El almacén es obligatorio.");
        }

        await EnsureWarehousesInScopeAsync([warehouseId], cancellationToken);
    }

    private async Task EnsureWarehousesInScopeAsync(
        IEnumerable<Guid> warehouseIds,
        CancellationToken cancellationToken)
    {
        var scoped = await ResolveScopedWarehouseIdsAsync(cancellationToken);
        if (scoped is null)
        {
            return;
        }

        if (scoped.Count == 0)
        {
            throw Forbidden(
                "AAA-SCOPE-0001",
                "Sin ámbito de planta no se puede operar almacenes.");
        }

        foreach (var warehouseId in warehouseIds.Distinct())
        {
            if (!scoped.Contains(warehouseId))
            {
                throw Forbidden(
                    "AAA-SCOPE-0001",
                    "El almacén está fuera del ámbito de planta.");
            }
        }
    }

    public async Task<IReadOnlyCollection<MovementView>> GetMovementsAsync(
        int limit = 200,
        CancellationToken cancellationToken = default)
    {
        if (limit is < 1 or > 1_000)
        {
            throw Validation(
                "AAA-INVENTORY-0002",
                "El límite debe estar entre 1 y 1000.");
        }

        return await ReadWithRlsAsync(
            async ct =>
            {
                var scopedWarehouses = await ResolveScopedWarehouseIdsAsync(ct);
                if (scopedWarehouses is { Count: 0 })
                {
                    return [];
                }

                var movements = _dbContext.StockMovements.AsNoTracking().AsQueryable();
                if (scopedWarehouses is not null)
                {
                    movements = movements.Where(value => scopedWarehouses.Contains(value.WarehouseId));
                }

                IReadOnlyCollection<MovementView> rows = await movements
            .OrderByDescending(value => value.PostedUtc)
            .ThenByDescending(value => value.Id)
            .Take(limit)
            .Select(value => new MovementView(
                value.Id,
                value.Type,
                value.MaterialId,
                value.WarehouseId,
                value.SignedQuantity,
                value.UnitSnapshot,
                value.OriginDocumentType,
                value.OriginDocumentId,
                value.OriginLineId,
                value.CorrelatedOperationId,
                value.ReversedMovementId,
                value.PostedUtc,
                value.Reason,
                value.ActorId))
            .ToListAsync(ct);
                return rows;
            },
            cancellationToken);
    }

    public async Task<ReconciliationResult> ReconcileStockAsync(
        CancellationToken cancellationToken = default)
    {
        await using var transaction =
            await _dbContext.Database.BeginTransactionAsync(cancellationToken);
        await _rlsSession.ApplyAsync(cancellationToken);
        var scopedWarehouses = await ResolveScopedWarehouseIdsAsync(cancellationToken);
        if (scopedWarehouses is { Count: 0 })
        {
            await transaction.CommitAsync(cancellationToken);
            return new ReconciliationResult(true, []);
        }

        var balanceQuery = _dbContext.StockBalances.AsNoTracking().AsQueryable();
        var ledgerQuery = _dbContext.StockMovements.AsNoTracking().AsQueryable();
        if (scopedWarehouses is not null)
        {
            balanceQuery = balanceQuery.Where(value => scopedWarehouses.Contains(value.WarehouseId));
            ledgerQuery = ledgerQuery.Where(value => scopedWarehouses.Contains(value.WarehouseId));
        }

        var balances = await balanceQuery.ToListAsync(cancellationToken);
        var ledger = await ledgerQuery
            .GroupBy(value => new
            {
                value.MaterialId,
                value.WarehouseId,
                value.LocationId,
                value.LotId,
                value.OwnerCustomerId,
            })
            .Select(group => new
            {
                group.Key.MaterialId,
                group.Key.WarehouseId,
                group.Key.LocationId,
                group.Key.LotId,
                group.Key.OwnerCustomerId,
                Quantity = group.Sum(value => value.SignedQuantity),
            })
            .ToListAsync(cancellationToken);

        var balanceMap = balances
            .GroupBy(value => (
                value.MaterialId,
                value.WarehouseId,
                value.LocationId,
                value.LotId,
                value.OwnerCustomerId))
            .ToDictionary(
                group => group.Key,
                group => group.Sum(value => value.Quantity));
        var ledgerMap = ledger.ToDictionary(
            value => (
                value.MaterialId,
                value.WarehouseId,
                value.LocationId,
                value.LotId,
                value.OwnerCustomerId),
            value => value.Quantity);
        var allKeys = balanceMap.Keys
            .Union(ledgerMap.Keys)
            .OrderBy(value => value.MaterialId)
            .ThenBy(value => value.WarehouseId)
            .ThenBy(value => value.LocationId)
            .ThenBy(value => value.LotId)
            .ThenBy(value => value.OwnerCustomerId);
        var differences = allKeys
            .Select(key =>
            {
                balanceMap.TryGetValue(key, out var balance);
                ledgerMap.TryGetValue(key, out var movementTotal);
                return new ReconciliationItem(
                    key.MaterialId,
                    key.WarehouseId,
                    balance,
                    movementTotal,
                    balance - movementTotal,
                    key.LocationId,
                    key.LotId,
                    key.OwnerCustomerId);
            })
            .Where(value => value.Difference != 0)
            .ToArray();
        await transaction.CommitAsync(cancellationToken);
        return new ReconciliationResult(differences.Length == 0, differences);
    }

    public async Task<DemoSeedResult> SeedDemoAsync(
        CancellationToken cancellationToken = default)
    {
        if (!_demoOptions.AllowSeed)
        {
            throw new LogisticsException(
                LogisticsErrorKind.Forbidden,
                "AAA-DEMO-0001",
                "La carga de demostración está desactivada.");
        }

        await using var transaction =
            await _dbContext.Database.BeginTransactionAsync(cancellationToken);
        await _rlsSession.ApplyAsync(cancellationToken);

        // Fail closed if the database already holds non-demo operational data.
        var hasForeignMaterials = await _dbContext.Materials.AnyAsync(
            value => value.Code != "DEMO-BOX" && value.Code != "DEMO-PALLET",
            cancellationToken);
        var hasForeignOrders = await _dbContext.PurchaseOrders.AnyAsync(cancellationToken)
            || await _dbContext.SalesOrders.IgnoreQueryFilters().AnyAsync(cancellationToken);
        if (hasForeignMaterials || hasForeignOrders)
        {
            throw new LogisticsException(
                LogisticsErrorKind.Conflict,
                "AAA-DEMO-0002",
                "seed-demo se niega: la base ya contiene datos que no son de demostración.");
        }

        var created = false;
        var unit = await _dbContext.UnitsOfMeasure
            .SingleOrDefaultAsync(value => value.Code == "EA", cancellationToken);
        if (unit is null)
        {
            unit = new UnitOfMeasure("EA", "Unidad", 0);
            _dbContext.UnitsOfMeasure.Add(unit);
            created = true;
        }

        var warehouse = await _dbContext.Warehouses
            .SingleOrDefaultAsync(value => value.Code == "MAIN", cancellationToken);
        if (warehouse is null)
        {
            warehouse = new Warehouse("MAIN", "Almacén principal");
            _dbContext.Warehouses.Add(warehouse);
            created = true;
        }

        var materialOne = await _dbContext.Materials
            .SingleOrDefaultAsync(
                value => value.Code == "DEMO-BOX",
                cancellationToken);
        if (materialOne is null)
        {
            materialOne = new Material(
                "DEMO-BOX",
                "Caja de demostración",
                unit.Id,
                12.50m,
                "EUR");
            _dbContext.Materials.Add(materialOne);
            created = true;
        }

        var materialTwo = await _dbContext.Materials
            .SingleOrDefaultAsync(
                value => value.Code == "DEMO-PALLET",
                cancellationToken);
        if (materialTwo is null)
        {
            materialTwo = new Material(
                "DEMO-PALLET",
                "Palé de demostración",
                unit.Id,
                85m,
                "EUR");
            _dbContext.Materials.Add(materialTwo);
            created = true;
        }

        if (!await _dbContext.Suppliers.AnyAsync(
                value => value.TaxId == "DEMO-SUPPLIER",
                cancellationToken))
        {
            _dbContext.Suppliers.Add(
                new Supplier(
                    "Proveedor de demostración",
                    "DEMO-SUPPLIER",
                    "Calle Prueba 1",
                    "Madrid",
                    "28001",
                    "ES"));
            created = true;
        }

        if (!await _dbContext.Customers.IgnoreQueryFilters().AnyAsync(
                value => value.TaxId == "DEMO-CUSTOMER",
                cancellationToken))
        {
            _dbContext.Customers.Add(
                new Customer(
                    "Cliente de demostración",
                    "DEMO-CUSTOMER",
                    "Avenida Ejemplo 2",
                    "Madrid",
                    "28002",
                    "ES"));
            created = true;
        }

        if (created)
        {
            await _dbContext.SaveChangesAsync(cancellationToken);
        }

        await transaction.CommitAsync(cancellationToken);

        var movements = new List<Guid>();
        foreach (var (material, quantity) in new[]
                 {
                     (materialOne, 100m),
                     (materialTwo, 20m),
                 })
        {
            var result = await PostAdjustmentAsync(
                new PostAdjustmentCommand(
                    $"seed-demo-opening-{material.Id:N}",
                    material.Id,
                    warehouse.Id,
                    quantity,
                    StockMovementType.Opening,
                    "Stock inicial de demostración"),
                cancellationToken);
            movements.AddRange(result.MovementIds);
        }

        return new DemoSeedResult(
            created,
            movements,
            created
                ? "Datos de demostración creados."
                : "Los datos de demostración ya existían; se verificó la apertura.");
    }
}

