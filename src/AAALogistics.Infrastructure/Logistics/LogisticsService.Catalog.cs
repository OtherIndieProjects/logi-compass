using System.Globalization;
using AAALogistics.Application.Abstractions;
using AAALogistics.Application.Logistics;
using AAALogistics.Domain.Catalog;
using AAALogistics.Domain.Inventory;
using AAALogistics.Domain.Purchasing;
using AAALogistics.Domain.Sales;
using AAALogistics.Domain.Studio;
using AAALogistics.Domain.Warehouse;
using AAALogistics.Infrastructure.Configuration;
using AAALogistics.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace AAALogistics.Infrastructure.Logistics;

public sealed partial class LogisticsService
{
    public async Task<UnitOfMeasureView> CreateUnitOfMeasureAsync(
        CreateUnitOfMeasureCommand command,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(command);
        await using var transaction =
            await _dbContext.Database.BeginTransactionAsync(cancellationToken);
        await _rlsSession.ApplyAsync(cancellationToken);
        var unit = new UnitOfMeasure(
            command.Code,
            command.Name,
            command.DecimalScale);
        if (await _dbContext.UnitsOfMeasure.AnyAsync(
                value => value.Code == unit.Code,
                cancellationToken))
        {
            throw Conflict(
                "AAA-CATALOG-0001",
                "Ya existe una unidad con ese código.");
        }

        _dbContext.UnitsOfMeasure.Add(unit);
        await _dbContext.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return ToView(unit);
    }

    public async Task<UnitOfMeasureView> UpdateUnitOfMeasureAsync(
        UpdateUnitOfMeasureCommand command,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(command);
        await using var transaction =
            await _dbContext.Database.BeginTransactionAsync(cancellationToken);
        await _rlsSession.ApplyAsync(cancellationToken);
        var unit = await _dbContext.UnitsOfMeasure.SingleOrDefaultAsync(
            value => value.Id == command.UnitId,
            cancellationToken)
            ?? throw NotFound(
                "AAA-CATALOG-0002",
                "La unidad indicada no existe.");
        unit.Update(command.Name, command.DecimalScale);
        await _dbContext.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return ToView(unit);
    }

    public async Task<EnsureDefaultUnitsResult> EnsureDefaultUnitsAsync(
        CancellationToken cancellationToken = default)
    {
        await using var transaction =
            await _dbContext.Database.BeginTransactionAsync(cancellationToken);
        await _rlsSession.ApplyAsync(cancellationToken);

        var defaults = new (string Code, string Name, int Scale)[]
        {
            ("UN", "Unidad", 0),
            ("KG", "Kilogramo", 3),
            ("L", "Litro", 3),
            ("PCS", "Piezas", 0),
        };

        var existing = await _dbContext.UnitsOfMeasure
            .Select(value => value.Code)
            .ToListAsync(cancellationToken);
        var existingSet = existing.ToHashSet(StringComparer.OrdinalIgnoreCase);
        var created = new List<string>();
        foreach (var (code, name, scale) in defaults)
        {
            if (existingSet.Contains(code))
            {
                continue;
            }

            _dbContext.UnitsOfMeasure.Add(new UnitOfMeasure(code, name, scale));
            created.Add(code);
        }

        if (created.Count > 0)
        {
            await _dbContext.SaveChangesAsync(cancellationToken);
        }

        await transaction.CommitAsync(cancellationToken);
        return new EnsureDefaultUnitsResult(created.Count, created);
    }

    public async Task<IReadOnlyCollection<UnitOfMeasureView>> ListUnitsAsync(
        CancellationToken cancellationToken = default)
    {
        return await ReadWithRlsAsync(
            async ct =>
            {
                IReadOnlyCollection<UnitOfMeasureView> rows =
                    await _dbContext.UnitsOfMeasure
                        .AsNoTracking()
                        .OrderBy(value => value.Code)
                        .Select(value => new UnitOfMeasureView(
                            value.Id,
                            value.Code,
                            value.Name,
                            value.DecimalScale))
                        .ToListAsync(ct);
                return rows;
            },
            cancellationToken);
    }

    public async Task<MaterialView> CreateMaterialAsync(
        CreateMaterialCommand command,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(command);
        await using var transaction =
            await _dbContext.Database.BeginTransactionAsync(cancellationToken);
        await _rlsSession.ApplyAsync(cancellationToken);
        if (!await _dbContext.UnitsOfMeasure.AnyAsync(
                value => value.Id == command.UnitId,
                cancellationToken))
        {
            throw NotFound(
                "AAA-CATALOG-0002",
                "La unidad indicada no existe.");
        }

        var material = new Material(
            command.Code,
            command.DisplayName,
            command.UnitId,
            command.CatalogPrice,
            command.Currency,
            command.ExternalId,
            command.RequiresLot,
            command.Description,
            command.CommodityCode,
            command.CountryOfOrigin);
        material.SetSupplierTrace(
            command.PreferredSupplierId,
            command.SupplierItemCode,
            command.SupplierLotCode);
        if (await _dbContext.Materials.AnyAsync(
                value => value.Code == material.Code,
                cancellationToken))
        {
            throw Conflict(
                "AAA-CATALOG-0003",
                "Ya existe un material con ese código.");
        }

        _dbContext.Materials.Add(material);
        await _dbContext.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return ToView(material);
    }

    public async Task<MaterialView> UpdateMaterialAsync(
        UpdateMaterialCommand command,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(command);
        await using var transaction =
            await _dbContext.Database.BeginTransactionAsync(cancellationToken);
        await _rlsSession.ApplyAsync(cancellationToken);
        var material = await _dbContext.Materials.SingleOrDefaultAsync(
            value => value.Id == command.MaterialId,
            cancellationToken)
            ?? throw NotFound(
                "AAA-CATALOG-0004",
                "El material indicado no existe.");
        material.Update(
            command.DisplayName,
            command.CatalogPrice,
            command.Currency,
            command.IsActive,
            command.ExternalId,
            command.Description);
        material.SetTradeProfile(command.CommodityCode, command.CountryOfOrigin);
        material.SetRequiresLot(command.RequiresLot);
        material.SetSupplierTrace(
            command.PreferredSupplierId,
            command.SupplierItemCode,
            command.SupplierLotCode);
        if (!command.IsActive)
        {
            material.Deactivate();
        }

        await _dbContext.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return ToView(material);
    }

    public async Task<IReadOnlyCollection<MaterialView>> ListMaterialsAsync(
        CancellationToken cancellationToken = default)
    {
        return await ReadWithRlsAsync(
            async ct =>
            {
                IReadOnlyCollection<MaterialView> rows = await _dbContext.Materials
                    .AsNoTracking()
                    .OrderBy(value => value.Code)
                    .Select(value => new MaterialView(
                        value.Id,
                        value.Code,
                        value.DisplayName,
                        value.Description,
                        value.UnitId,
                        value.CatalogPrice,
                        value.Currency,
                        value.IsActive,
                        value.ExternalId,
                        value.RequiresLot,
                        value.CommodityCode,
                        value.CountryOfOrigin,
                        value.PreferredSupplierId,
                        value.SupplierItemCode,
                        value.SupplierLotCode))
                    .ToListAsync(ct);
                return rows;
            },
            cancellationToken);
    }

    public async Task<WarehouseView> CreateWarehouseAsync(
        CreateWarehouseCommand command,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(command);
        await using var transaction =
            await _dbContext.Database.BeginTransactionAsync(cancellationToken);
        await _rlsSession.ApplyAsync(cancellationToken);
        var enrollPlantId = await ResolveCreateWarehousePlantAsync(cancellationToken);
        var siteKind = ParseSiteKind(command.SiteKind);
        var warehouse = new Warehouse(command.Code, command.Name, siteKind);
        if (await _dbContext.Warehouses.AnyAsync(
                value => value.Code == warehouse.Code,
                cancellationToken))
        {
            throw Conflict(
                "AAA-INVENTORY-0001",
                "Ya existe un almacén con ese código.");
        }

        _dbContext.Warehouses.Add(warehouse);
        _dbContext.LocationNodes.Add(
            new LocationNode(
                warehouse.Id,
                warehouse.Code,
                warehouse.Name,
                LocationNodeKind.Root,
                null));
        if (enrollPlantId is Guid plantId)
        {
            _dbContext.PlantWarehouses.Add(new PlantWarehouse(plantId, warehouse.Id));
        }

        await _dbContext.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return ToView(warehouse);
    }

    /// <summary>
    /// Planta a enrolar en la misma transacción. Admin sin planta no enrola.
    /// Un caller autenticado que no es admin y no tiene planta ni sociedad no puede crear un almacén huérfano.
    /// </summary>
    private async Task<Guid?> ResolveCreateWarehousePlantAsync(
        CancellationToken cancellationToken)
    {
        if (_requestContext.UserId is not Guid userId)
        {
            return null;
        }

        var ctx = await _dbContext.UserOrgContexts
            .AsNoTracking()
            .SingleOrDefaultAsync(value => value.UserId == userId, cancellationToken);
        if (!CallerIsAdmin())
        {
            if (ctx?.PlantId is not Guid)
            {
                throw Forbidden(
                    "AAA-SCOPE-0001",
                    "Sin planta asignada no se puede crear almacenes.");
            }

            return ctx.PlantId;
        }

        return ctx?.PlantId;
    }

    public async Task DeleteWarehouseAsync(
        Guid warehouseId,
        CancellationToken cancellationToken = default)
    {
        await using var transaction =
            await _dbContext.Database.BeginTransactionAsync(cancellationToken);
        await _rlsSession.ApplyAsync(cancellationToken);
        await EnsureWarehousesInScopeAsync([warehouseId], cancellationToken);
        var warehouse = await _dbContext.Warehouses.SingleOrDefaultAsync(
            value => value.Id == warehouseId,
            cancellationToken)
            ?? throw NotFound(
                "AAA-INVENTORY-0002",
                "El almacén indicado no existe.");

        if (await _dbContext.StockBalances.AnyAsync(
                value => value.WarehouseId == warehouseId && value.Quantity > 0,
                cancellationToken))
        {
            throw Conflict(
                "AAA-WH-0011",
                "No se puede eliminar: hay stock. Traslade o ajuste a cero primero.");
        }

        if (warehouse.DeletedAtUtc is not null)
        {
            await transaction.CommitAsync(cancellationToken);
            return;
        }

        if (await _dbContext.StockReservations.AnyAsync(
                value => value.WarehouseId == warehouseId,
                cancellationToken))
        {
            throw Conflict(
                "AAA-WH-0013",
                "No se puede eliminar: hay reservas de stock activas.");
        }

        var locationIds = await _dbContext.LocationNodes
            .Where(value => value.WarehouseId == warehouseId && value.DeletedAtUtc == null)
            .Select(value => value.Id)
            .ToListAsync(cancellationToken);
        if (locationIds.Count > 0
            && await _dbContext.PrepPickLines.AnyAsync(
                value => locationIds.Contains(value.SuggestedLocationId),
                cancellationToken))
        {
            throw Conflict(
                "AAA-WH-0014",
                "No se puede eliminar: está referenciado en picking.");
        }

        if (await _dbContext.PurchaseOrders.AnyAsync(
                value => value.DefaultWarehouseId == warehouseId,
                cancellationToken)
            || await _dbContext.SalesOrders.AnyAsync(
                value => value.DefaultWarehouseId == warehouseId,
                cancellationToken)
            || await _dbContext.GoodsReceipts.AnyAsync(
                value => value.DefaultWarehouseId == warehouseId,
                cancellationToken)
            || await _dbContext.Deliveries.AnyAsync(
                value => value.DefaultWarehouseId == warehouseId,
                cancellationToken)
            || await _dbContext.InventoryCounts.AnyAsync(
                value => value.WarehouseId == warehouseId,
                cancellationToken)
            || await _dbContext.PurchaseRequisitions.AnyAsync(
                value => value.WarehouseId == warehouseId,
                cancellationToken))
        {
            throw Conflict(
                "AAA-WH-0015",
                "No se puede eliminar: hay documentos (pedidos, recepciones, entregas, recuentos) que lo referencian. Desactive el almacén.");
        }

        var hasHistory = await _dbContext.StockMovements.AnyAsync(
            value => value.WarehouseId == warehouseId,
            cancellationToken);

        var emptyBalances = await _dbContext.StockBalances
            .Where(value => value.WarehouseId == warehouseId && value.Quantity == 0)
            .ToListAsync(cancellationToken);
        if (emptyBalances.Count > 0)
        {
            _dbContext.StockBalances.RemoveRange(emptyBalances);
        }

        var nodes = await _dbContext.LocationNodes
            .Where(value => value.WarehouseId == warehouseId && value.DeletedAtUtc == null)
            .ToListAsync(cancellationToken);

        if (hasHistory)
        {
            // Tombstone: conserva FK de movimientos / anti-fraude.
            var utc = DateTimeOffset.UtcNow;
            foreach (var node in nodes)
            {
                node.MarkDeleted(utc);
            }

            warehouse.MarkDeleted(utc);
        }
        else
        {
            var plantLinks = await _dbContext.PlantWarehouses
                .Where(value => value.WarehouseId == warehouseId)
                .ToListAsync(cancellationToken);
            if (plantLinks.Count > 0)
            {
                _dbContext.PlantWarehouses.RemoveRange(plantLinks);
            }

            if (nodes.Count > 0)
            {
                _dbContext.LocationNodes.RemoveRange(nodes);
            }

            _dbContext.Warehouses.Remove(warehouse);
        }

        await _dbContext.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }

    public async Task<WarehouseView> UpdateWarehouseAsync(
        UpdateWarehouseCommand command,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(command);
        await using var transaction =
            await _dbContext.Database.BeginTransactionAsync(cancellationToken);
        await _rlsSession.ApplyAsync(cancellationToken);
        await EnsureWarehousesInScopeAsync([command.WarehouseId], cancellationToken);
        var warehouse = await _dbContext.Warehouses.SingleOrDefaultAsync(
            value => value.Id == command.WarehouseId,
            cancellationToken)
            ?? throw NotFound(
                "AAA-INVENTORY-0002",
                "El almacén indicado no existe.");
        if (warehouse.DeletedAtUtc is not null)
        {
            throw Conflict(
                "AAA-WH-0016",
                "El almacén está eliminado; no se puede modificar.");
        }

        var siteKind = string.IsNullOrWhiteSpace(command.SiteKind)
            ? (WarehouseSiteKind?)null
            : ParseSiteKind(command.SiteKind);
        warehouse.Update(command.Name, siteKind);
        if (command.IsActive is { } isActive)
        {
            if (isActive)
            {
                warehouse.Activate();
            }
            else
            {
                warehouse.Deactivate();
            }
        }

        await _dbContext.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return ToView(warehouse);
    }

    public async Task<WarehouseView> GetWarehouseAsync(
        Guid warehouseId,
        CancellationToken cancellationToken = default)
    {
        return await ReadWithRlsAsync(
            async ct =>
            {
                await EnsureWarehousesInScopeAsync([warehouseId], ct);
                var warehouse = await _dbContext.Warehouses.AsNoTracking()
                    .SingleOrDefaultAsync(
                        value => value.Id == warehouseId && value.DeletedAtUtc == null,
                        ct)
                    ?? throw NotFound(
                        "AAA-INVENTORY-0002",
                        "El almacén indicado no existe.");
                return ToView(warehouse);
            },
            cancellationToken);
    }

    public async Task<IReadOnlyCollection<WarehouseView>> ListWarehousesForPortalAsync(
        CancellationToken cancellationToken = default)
    {
        return await ReadWithRlsAsync(
            async ct =>
            {
                var warehouse = await ResolvePortalFulfillmentWarehouseAsync(ct);
                return warehouse is null
                    ? Array.Empty<WarehouseView>()
                    : new[] { ToView(warehouse) };
            },
            cancellationToken);
    }

    private async Task<Guid?> ResolvePortalFulfillmentWarehouseIdAsync(
        CancellationToken cancellationToken)
    {
        var warehouse = await ResolvePortalFulfillmentWarehouseAsync(cancellationToken);
        return warehouse?.Id;
    }

    /// <summary>
    /// Un solo almacén de expedición: código configurado, o el primero activo
    /// filtrado por SiteKind y sociedad.
    /// </summary>
    private Task<Warehouse?> ResolvePortalFulfillmentWarehouseAsync(
        CancellationToken cancellationToken) =>
        WarehouseScope.ResolvePortalFulfillmentWarehouseAsync(
            _dbContext,
            _requestContext,
            _portalOptions,
            cancellationToken);

    public async Task<IReadOnlyCollection<WarehouseView>> ListWarehousesAsync(
        string? siteKind = null,
        bool activeOnly = false,
        CancellationToken cancellationToken = default)
    {
        WarehouseSiteKind? filter = null;
        if (!string.IsNullOrWhiteSpace(siteKind))
        {
            filter = ParseSiteKind(siteKind);
        }

        return await ReadWithRlsAsync(
            async ct =>
            {
                var scopedWarehouses = await ResolveScopedWarehouseIdsAsync(ct);
                if (scopedWarehouses is { Count: 0 })
                {
                    return [];
                }

                var query = _dbContext.Warehouses.AsNoTracking()
                    .Where(value => value.DeletedAtUtc == null);
                if (scopedWarehouses is not null)
                {
                    query = query.Where(value => scopedWarehouses.Contains(value.Id));
                }

                if (filter is { } kind)
                {
                    query = query.Where(value => value.SiteKind == kind);
                }

                if (activeOnly)
                {
                    query = query.Where(value => value.IsActive);
                }

                var entities = await query
                    .OrderBy(value => value.Code)
                    .ToListAsync(ct);
                IReadOnlyCollection<WarehouseView> rows = entities
                    .Select(ToView)
                    .ToArray();
                return rows;
            },
            cancellationToken);
    }

    public async Task<PartyView> CreateSupplierAsync(
        CreatePartyCommand command,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(command);
        await using var transaction =
            await _dbContext.Database.BeginTransactionAsync(cancellationToken);
        await _rlsSession.ApplyAsync(cancellationToken);
        if (await _dbContext.Suppliers.AnyAsync(
                value => value.TaxId == command.TaxId.ToUpper(),
                cancellationToken))
        {
            throw Conflict(
                "AAA-PURCHASE-0001",
                "Ya existe un proveedor con ese identificador fiscal.");
        }

        var supplier = new Supplier(
            command.Name,
            command.TaxId,
            command.AddressLine1,
            command.City,
            command.PostalCode,
            command.CountryCode,
            command.AddressLine2,
            command.Region,
            command.ExternalId,
            command.LeadTimeDays);
        _dbContext.Suppliers.Add(supplier);
        await _dbContext.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return ToView(supplier);
    }

    public async Task<PartyView> UpdateSupplierAsync(
        UpdatePartyCommand command,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(command);
        await using var transaction =
            await _dbContext.Database.BeginTransactionAsync(cancellationToken);
        await _rlsSession.ApplyAsync(cancellationToken);
        var supplier = await _dbContext.Suppliers.SingleOrDefaultAsync(
            value => value.Id == command.PartyId,
            cancellationToken)
            ?? throw NotFound(
                "AAA-PURCHASE-0002",
                "El proveedor indicado no existe.");
        supplier.Update(
            command.Name,
            command.AddressLine1,
            command.City,
            command.PostalCode,
            command.CountryCode,
            command.IsActive,
            command.AddressLine2,
            command.Region,
            command.ExternalId,
            command.LeadTimeDays);
        if (!command.IsActive)
        {
            supplier.Deactivate();
        }

        await _dbContext.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return ToView(supplier);
    }

    public async Task<IReadOnlyCollection<PartyView>> ListSuppliersAsync(
        CancellationToken cancellationToken = default)
    {
        return await ReadWithRlsAsync(
            async ct =>
            {
                IReadOnlyCollection<PartyView> rows = await _dbContext.Suppliers
                    .AsNoTracking()
                    .OrderBy(value => value.Name)
                    .Select(value => new PartyView(
                        value.Id,
                        value.Name,
                        value.TaxId,
                        value.City,
                        value.CountryCode,
                        value.IsActive,
                        value.ExternalId,
                        value.AddressLine1,
                        value.AddressLine2,
                        value.Region,
                        value.PostalCode,
                        value.LeadTimeDays))
                    .ToListAsync(ct);
                return rows;
            },
            cancellationToken);
    }

    public async Task<PartyView> CreateCustomerAsync(
        CreatePartyCommand command,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(command);
        await using var transaction =
            await _dbContext.Database.BeginTransactionAsync(cancellationToken);
        await _rlsSession.ApplyAsync(cancellationToken);
        if (await _dbContext.Customers.IgnoreQueryFilters().AnyAsync(
                value => value.TaxId == command.TaxId.ToUpper(),
                cancellationToken))
        {
            throw Conflict(
                "AAA-SALES-0001",
                "Ya existe un cliente con ese identificador fiscal.");
        }

        var customer = new Customer(
            command.Name,
            command.TaxId,
            command.AddressLine1,
            command.City,
            command.PostalCode,
            command.CountryCode,
            command.AddressLine2,
            command.Region,
            command.ExternalId);
        _dbContext.Customers.Add(customer);
        await _dbContext.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return ToView(customer);
    }

    public async Task<PartyView> UpdateCustomerAsync(
        UpdatePartyCommand command,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(command);
        await using var transaction =
            await _dbContext.Database.BeginTransactionAsync(cancellationToken);
        await _rlsSession.ApplyAsync(cancellationToken);
        var customer = await _dbContext.Customers.SingleOrDefaultAsync(
            value => value.Id == command.PartyId,
            cancellationToken)
            ?? throw NotFound(
                "AAA-SALES-0002",
                "El cliente indicado no existe.");
        customer.Update(
            command.Name,
            command.AddressLine1,
            command.City,
            command.PostalCode,
            command.CountryCode,
            command.IsActive,
            command.AddressLine2,
            command.Region,
            command.ExternalId);
        if (!command.IsActive)
        {
            customer.Deactivate();
        }

        await _dbContext.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return ToView(customer);
    }

    public async Task<IReadOnlyCollection<PartyView>> ListCustomersAsync(
        CancellationToken cancellationToken = default)
    {
        return await ReadWithRlsAsync(
            async ct =>
            {
                IReadOnlyCollection<PartyView> rows = await _dbContext.Customers
                    .AsNoTracking()
                    .OrderBy(value => value.Name)
                    .Select(value => new PartyView(
                        value.Id,
                        value.Name,
                        value.TaxId,
                        value.City,
                        value.CountryCode,
                        value.IsActive,
                        value.ExternalId,
                        value.AddressLine1,
                        value.AddressLine2,
                        value.Region,
                        value.PostalCode))
                    .ToListAsync(ct);
                return rows;
            },
            cancellationToken);
    }
}

