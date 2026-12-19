using System.Globalization;
using AAALogistics.Application.Abstractions;
using AAALogistics.Application.Logistics;
using AAALogistics.Domain.Catalog;
using AAALogistics.Domain.Inventory;
using AAALogistics.Domain.Purchasing;
using AAALogistics.Domain.Sales;
using AAALogistics.Domain.Warehouse;
using AAALogistics.Infrastructure.Configuration;
using AAALogistics.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace AAALogistics.Infrastructure.Logistics;

public sealed partial class LogisticsService(
    ApplicationDbContext dbContext,
    IClock clock,
    IRequestContext requestContext,
    ICustomerRlsSession rlsSession,
    IOptions<DemoOptions> demoOptions,
    IIndustrialLogisticsService industrialLogistics,
    IOptions<PortalOptions> portalOptions,
    IOperationsRealtime? operationsRealtime = null) : ILogisticsService
{
    private readonly ApplicationDbContext _dbContext =
        dbContext ?? throw new ArgumentNullException(nameof(dbContext));

    private readonly IClock _clock =
        clock ?? throw new ArgumentNullException(nameof(clock));

    private readonly IRequestContext _requestContext =
        requestContext ?? throw new ArgumentNullException(nameof(requestContext));

    private readonly ICustomerRlsSession _rlsSession =
        rlsSession ?? throw new ArgumentNullException(nameof(rlsSession));

    private readonly DemoOptions _demoOptions =
        demoOptions?.Value ?? throw new ArgumentNullException(nameof(demoOptions));

    private readonly IIndustrialLogisticsService _industrial =
        industrialLogistics
        ?? throw new ArgumentNullException(nameof(industrialLogistics));

    private readonly PortalOptions _portalOptions =
        portalOptions?.Value ?? throw new ArgumentNullException(nameof(portalOptions));

    private readonly IOperationsRealtime _operationsRealtime =
        operationsRealtime ?? new NullOperationsRealtime();

    private sealed class NullOperationsRealtime : IOperationsRealtime
    {
        public Task NotifyStockChangedAsync(
            Guid warehouseId,
            string message,
            CancellationToken cancellationToken = default)
        {
            _ = warehouseId;
            _ = message;
            cancellationToken.ThrowIfCancellationRequested();
            return Task.CompletedTask;
        }
    }

    private async Task NotifyStockAsync(
        Guid warehouseId,
        string message,
        CancellationToken cancellationToken)
    {
        // Stock is already committed. Realtime must not fail the HTTP response.
        _ = cancellationToken;
        try
        {
            await _operationsRealtime.NotifyStockChangedAsync(
                warehouseId,
                message,
                CancellationToken.None);
        }
        catch (Exception)
        {
            // Swallow SignalR / cancellation errors after commit.
        }
    }

    private async Task<T> ReadWithRlsAsync<T>(
        Func<CancellationToken, Task<T>> query,
        CancellationToken cancellationToken)
    {
        await using var transaction =
            await _dbContext.Database.BeginTransactionAsync(cancellationToken);
        await _rlsSession.ApplyAsync(cancellationToken);
        var result = await query(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return result;
    }

    private async Task<Dictionary<Guid, (Material Material, UnitOfMeasure Unit)>>
        LoadMaterialsAsync(
            IEnumerable<Guid> materialIds,
            CancellationToken cancellationToken)
    {
        var ids = materialIds.Distinct().ToArray();
        var values = await (
            from material in _dbContext.Materials
            join unit in _dbContext.UnitsOfMeasure
                on material.UnitId equals unit.Id
            where ids.Contains(material.Id) && material.IsActive
            select new { Material = material, Unit = unit })
            .ToListAsync(cancellationToken);
        if (values.Count != ids.Length)
        {
            throw NotFound(
                "AAA-CATALOG-0004",
                "Uno o más materiales no existen o no están activos.");
        }

        return values.ToDictionary(
            value => value.Material.Id,
            value => (value.Material, value.Unit));
    }

    private static (Material Material, UnitOfMeasure Unit) GetMaterial(
        IReadOnlyDictionary<Guid, (Material Material, UnitOfMeasure Unit)> values,
        Guid materialId) =>
        values.TryGetValue(materialId, out var value)
            ? value
            : throw NotFound(
                "AAA-CATALOG-0005",
                "El material indicado no existe.");

    private static void EnsureQuantityScale(
        decimal quantity,
        UnitOfMeasure unit)
    {
        if (quantity <= 0)
        {
            throw Validation(
                "AAA-INVENTORY-0003",
                "La cantidad debe ser positiva.");
        }

        if (decimal.Round(quantity, unit.DecimalScale) != quantity)
        {
            throw Validation(
                "AAA-INVENTORY-0004",
                $"La cantidad supera la escala permitida por {unit.Code}.");
        }
    }

    private async Task<string> TakeDocumentNumberAsync(
        string documentType,
        string prefix,
        CancellationToken cancellationToken)
    {
        var lockKey = $"document-number:{documentType}";
        await _dbContext.Database.ExecuteSqlInterpolatedAsync(
            $"SELECT pg_advisory_xact_lock(hashtextextended({lockKey}, 0))",
            cancellationToken);
        var range = await _dbContext.DocumentNumberRanges
            .SingleOrDefaultAsync(
                value => value.DocumentType == documentType,
                cancellationToken);
        if (range is null)
        {
            range = new DocumentNumberRange(documentType, prefix);
            _dbContext.DocumentNumberRanges.Add(range);
        }

        return range.TakeNext();
    }

    private static UnitOfMeasureView ToView(UnitOfMeasure value) =>
        new(value.Id, value.Code, value.Name, value.DecimalScale);

    private static MaterialView ToView(Material value) =>
        new(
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
            value.SupplierLotCode);

    private static WarehouseView ToView(Warehouse value) =>
        new(
            value.Id,
            value.Code,
            value.Name,
            value.SiteKind.ToString(),
            value.LifecycleStatus.ToString(),
            value.IsActive,
            value.Department);

    private static WarehouseSiteKind ParseSiteKind(string? siteKind)
    {
        if (string.IsNullOrWhiteSpace(siteKind))
            return WarehouseSiteKind.Generic;

        if (Enum.TryParse<WarehouseSiteKind>(siteKind.Trim(), ignoreCase: true, out var parsed)
            && Enum.IsDefined(parsed))
        {
            return parsed;
        }

        throw Validation(
            "AAA-WH-SITEKIND",
            $"Tipo de almacén no válido: '{siteKind}'. Use: {string.Join(", ", Enum.GetNames<WarehouseSiteKind>())}.");
    }

    private static PartyView ToView(Supplier value) =>
        new(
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
            value.LeadTimeDays);

    private static PartyView ToView(Customer value) =>
        new(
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
            value.PostalCode);

    private static PurchaseOrderView ToView(
        PurchaseOrder order,
        IEnumerable<PurchaseOrderLine> lines) =>
        new(
            order.Id,
            order.Number,
            order.Status.ToString(),
            lines.Select(value => new OrderLineView(
                value.Id,
                value.MaterialId,
                value.RequestedQuantity,
                value.ConfirmedQuantity,
                value.PostedQuantity,
                value.CancelledQuantity,
                value.OpenQuantity)).ToArray(),
            order.SupplierId);

    private static string JoinAddress(SalesOrder order)
    {
        var parts = new[]
        {
            order.DeliveryAddressLine1,
            order.DeliveryAddressLine2,
            order.DeliveryPostalCode,
            order.DeliveryCity,
            order.DeliveryRegion,
            order.DeliveryCountryCode,
        };
        return string.Join(", ", parts.Where(part => !string.IsNullOrWhiteSpace(part)));
    }

    private static SalesOrderView ToView(
        SalesOrder order,
        IEnumerable<SalesOrderLine> lines) =>
        new(
            order.Id,
            order.Number,
            order.Status.ToString(),
            lines.Select(value => new OrderLineView(
                value.Id,
                value.MaterialId,
                value.RequestedQuantity,
                value.ConfirmedQuantity,
                value.PostedQuantity,
                value.CancelledQuantity,
                value.OpenQuantity)).ToArray(),
            order.CustomerId,
            order.Incoterms,
            order.CustomsReference,
            order.RequestedDeliveryDate,
            order.ExternalId,
            JoinAddress(order));

    private async Task EnsureWarehouseOperationalAsync(
        Guid warehouseId,
        string notFoundCode,
        CancellationToken cancellationToken)
    {
        var warehouse = await _dbContext.Warehouses.SingleOrDefaultAsync(
            value => value.Id == warehouseId,
            cancellationToken)
            ?? throw NotFound(notFoundCode, "El almacén indicado no existe.");
        if (warehouse.DeletedAtUtc is not null || !warehouse.IsActive)
        {
            throw Conflict(
                "AAA-WH-0019",
                "El almacén está desactivado o eliminado; no se puede usar en operaciones.");
        }
    }

    private static LogisticsException Validation(
        string code,
        string message) =>
        new(LogisticsErrorKind.Validation, code, message);

    private static LogisticsException NotFound(
        string code,
        string message) =>
        new(LogisticsErrorKind.NotFound, code, message);

    private static LogisticsException Conflict(
        string code,
        string message) =>
        new(LogisticsErrorKind.Conflict, code, message);

    private static LogisticsException Forbidden(
        string code,
        string message) =>
        new(LogisticsErrorKind.Forbidden, code, message);
}
