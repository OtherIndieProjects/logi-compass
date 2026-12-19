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
using AAALogistics.Domain.Security;
using AAALogistics.Domain.Warehouse;
using AAALogistics.Infrastructure.Configuration;
using AAALogistics.Infrastructure.Documents;
using AAALogistics.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace AAALogistics.Infrastructure.Logistics;

public sealed partial class ExtendedLogisticsService(
    ApplicationDbContext dbContext,
    IClock clock,
    IRequestContext requestContext,
    ICustomerRlsSession rlsSession,
    IHostEnvironment hostEnvironment,
    IVerifactuSubmitter verifactuSubmitter,
    IIndustrialLogisticsService industrial,
    IAppBrandingStore brandingStore,
    IOptions<PortalOptions> portalOptions,
    ILogisticsService logistics) : IExtendedLogisticsService
{
    private const int MaxSealPngBytes = 512 * 1024;

    private static readonly JsonSerializerOptions IdempotencyJsonOptions =
        new(JsonSerializerDefaults.Web);

    private static ReadOnlySpan<byte> PngSignature => [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];

    private readonly ApplicationDbContext _db = dbContext;
    private readonly IClock _clock = clock;
    private readonly IRequestContext _requestContext = requestContext;
    private readonly ICustomerRlsSession _rlsSession = rlsSession;
    private readonly IHostEnvironment _hostEnvironment = hostEnvironment;
    private readonly IVerifactuSubmitter _verifactuSubmitter = verifactuSubmitter;
    private readonly IIndustrialLogisticsService _industrial = industrial;
    private readonly IAppBrandingStore _brandingStore = brandingStore;
    private readonly PortalOptions _portalOptions =
        portalOptions?.Value ?? throw new ArgumentNullException(nameof(portalOptions));
    private readonly ILogisticsService _logistics = logistics;

    private async Task<string?> BrandNameAsync(CancellationToken cancellationToken)
    {
        var brand = await _brandingStore.GetAsync(cancellationToken);
        return string.IsNullOrWhiteSpace(brand.DisplayName) ? null : brand.DisplayName;
    }

    private async Task<byte[]?> BrandLogoPngAsync(CancellationToken cancellationToken)
    {
        var logo = await _brandingStore.TryReadLogoAsync(cancellationToken);
        return logo is { ContentType: "image/png" } ? logo.Value.Bytes : null;
    }

    private bool CallerIsAdmin() =>
        _requestContext.Roles.Any(role =>
            string.Equals(role, AppRoles.Admin, StringComparison.Ordinal));

    /// <summary>
    /// null = unrestricted (Admin / CLI). Customer = portal fulfillment warehouse only, never null.
    /// Empty set = authenticated user without plant/company (deny).
    /// </summary>
    private async Task<HashSet<Guid>?> ResolveScopedWarehouseIdsAsync(
        CancellationToken cancellationToken)
    {
        if (_requestContext.CustomerId is not null)
        {
            var fulfillmentId = await WarehouseScope.ResolvePortalFulfillmentWarehouseIdAsync(
                _db,
                _requestContext,
                _portalOptions,
                cancellationToken);
            return fulfillmentId is Guid id
                ? new HashSet<Guid> { id }
                : new HashSet<Guid>();
        }

        if (CallerIsAdmin() || _requestContext.UserId is not Guid userId)
        {
            return null;
        }

        var ctx = await _db.UserOrgContexts.AsNoTracking()
            .SingleOrDefaultAsync(value => value.UserId == userId, cancellationToken);
        if (ctx is null || (ctx.PlantId is null && ctx.CompanyId is null))
        {
            return [];
        }

        IQueryable<Domain.Studio.PlantWarehouse> query = _db.PlantWarehouses.AsNoTracking();
        if (ctx.PlantId is Guid plantId)
        {
            query = query.Where(value => value.PlantId == plantId);
        }
        else if (ctx.CompanyId is Guid companyId)
        {
            var plantIds = _db.Plants.AsNoTracking()
                .Where(value => value.CompanyId == companyId)
                .Select(value => value.Id);
            query = query.Where(value => plantIds.Contains(value.PlantId));
        }

        var ids = await query.Select(value => value.WarehouseId).Distinct().ToListAsync(cancellationToken);
        return ids.ToHashSet();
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
            throw new LogisticsException(
                LogisticsErrorKind.Forbidden,
                "AAA-SCOPE-0001",
                "Sin ámbito de planta no se puede operar almacenes.");
        }

        foreach (var warehouseId in warehouseIds.Distinct())
        {
            if (!scoped.Contains(warehouseId))
            {
                throw new LogisticsException(
                    LogisticsErrorKind.Forbidden,
                    "AAA-SCOPE-0001",
                    "El almacén está fuera del ámbito de planta.");
            }
        }
    }

    private async Task ExpireQuotesAsync(CancellationToken cancellationToken)
    {
        var today = DateOnly.FromDateTime(_clock.UtcNow.UtcDateTime);
        var expired = await _db.Quotes
            .Where(value =>
                value.ValidUntil < today
                && (value.Status == QuoteStatus.Draft || value.Status == QuoteStatus.Sent))
            .ToListAsync(cancellationToken);
        if (expired.Count == 0)
        {
            return;
        }

        foreach (var quote in expired)
        {
            quote.MarkExpired();
        }

        await _db.SaveChangesAsync(cancellationToken);
    }

    private async Task<Quote> LoadQuoteAsync(Guid quoteId, CancellationToken cancellationToken)
    {
        await ExpireQuotesAsync(cancellationToken);
        return await _db.Quotes.SingleOrDefaultAsync(value => value.Id == quoteId, cancellationToken)
            ?? throw new LogisticsException(
                LogisticsErrorKind.NotFound,
                "AAA-QUOTE-0006",
                "Presupuesto no encontrado.");
    }

    private static QuoteView ToQuoteView(Quote quote, IReadOnlyCollection<QuoteLine> lines) =>
        new(
            quote.Id,
            quote.Number,
            quote.Status.ToString(),
            quote.CustomerId,
            quote.DefaultWarehouseId,
            quote.IssueDate,
            quote.ValidUntil,
            quote.Currency,
            quote.TaxRate,
            quote.NetAmount,
            quote.TaxAmount,
            quote.TotalAmount,
            quote.SalesOrderId,
            quote.Notes,
            lines.Select(line =>
                new QuoteLineView(
                    line.Id,
                    line.MaterialId,
                    line.Description,
                    line.Quantity,
                    line.UnitPrice,
                    line.TaxRate,
                    line.NetAmount)).ToArray());

    private async Task RegeneratePrepPicksAsync(
        SalesOrder order,
        CancellationToken cancellationToken)
    {
        var existing = await _db.PrepPickLines
            .Where(value => value.SalesOrderId == order.Id)
            .ToListAsync(cancellationToken);

        // Keep confirmed/consumed picks so re-Join/wave cannot wipe DN binding.
        var disposable = existing
            .Where(value =>
                value.ConfirmedQuantity <= 0
                && value.ConsumedQuantity <= 0)
            .ToList();
        if (disposable.Count > 0)
        {
            _db.PrepPickLines.RemoveRange(disposable);
        }

        var retainedByLine = existing
            .Where(value =>
                value.ConfirmedQuantity > 0
                || value.ConsumedQuantity > 0)
            .GroupBy(value => value.SalesOrderLineId)
            .ToDictionary(
                group => group.Key,
                group => group.Sum(value => value.RemainingConfirmed));

        var lines = await _db.SalesOrderLines
            .Where(value => value.SalesOrderId == order.Id)
            .ToListAsync(cancellationToken);
        foreach (var line in lines)
        {
            var open = line.OpenQuantity;
            if (open <= 0)
            {
                continue;
            }

            retainedByLine.TryGetValue(line.Id, out var covered);
            var need = open - covered;
            if (need <= 0)
            {
                continue;
            }

            var customer = await _db.Customers.AsNoTracking()
                .SingleOrDefaultAsync(value => value.Id == order.CustomerId, cancellationToken);
            DateOnly? notBefore = customer?.MinShelfLifeDays is int days
                ? DateOnly.FromDateTime(_clock.UtcNow.UtcDateTime).AddDays(days)
                : null;
            var suggestions = await SuggestFefoAsync(
                line.MaterialId,
                order.DefaultWarehouseId,
                need,
                cancellationToken,
                notBefore);
            foreach (var suggestion in suggestions)
            {
                _db.PrepPickLines.Add(
                    new PrepPickLine(
                        order.Id,
                        line.Id,
                        line.MaterialId,
                        suggestion.LocationId,
                        suggestion.LotId == Guid.Empty
                            ? null
                            : suggestion.LotId,
                        suggestion.Quantity));
            }
        }
    }

    private async Task<IReadOnlyList<(Guid LocationId, Guid LotId, decimal Quantity)>> SuggestFefoAsync(
        Guid materialId,
        Guid warehouseId,
        decimal quantity,
        CancellationToken cancellationToken,
        DateOnly? notBefore = null)
    {
        // House stock only — same owner grain DN/Confirm use by default.
        var balances = await _db.StockBalances
            .AsNoTracking()
            .Where(value =>
                value.MaterialId == materialId
                && value.WarehouseId == warehouseId
                && value.Status == StockStatus.Available
                && value.Quantity > 0
                && value.OwnerCustomerId == Guid.Empty)
            .ToListAsync(cancellationToken);
        var lotIds = balances
            .Select(value => value.LotId)
            .Where(value => value != Guid.Empty)
            .Distinct()
            .ToArray();
        var lots = await _db.Lots
            .AsNoTracking()
            .Where(value => lotIds.Contains(value.Id))
            .ToDictionaryAsync(value => value.Id, cancellationToken);

        var ordered = balances
            .Select(balance =>
            {
                DateOnly? expiry = null;
                if (balance.LotId != Guid.Empty
                    && lots.TryGetValue(balance.LotId, out var lot))
                {
                    expiry = lot.ExpiryDate;
                }

                return (Balance: balance, Expiry: expiry);
            })
            .Where(value => notBefore is null || (value.Expiry is DateOnly expiry && expiry >= notBefore))
            .OrderBy(value => value.Expiry is null)
            .ThenBy(value => value.Expiry)
            .ThenBy(value => value.Balance.LotId)
            .ThenBy(value => value.Balance.LocationId)
            .ToArray();

        var remaining = quantity;
        var result = new List<(Guid LocationId, Guid LotId, decimal Quantity)>();
        foreach (var entry in ordered)
        {
            if (remaining <= 0)
            {
                break;
            }

            var take = Math.Min(remaining, entry.Balance.Quantity);
            result.Add(
                (entry.Balance.LocationId, entry.Balance.LotId, take));
            remaining -= take;
        }

        return result;
    }

    private static PrepPickLineView ToPrepPick(PrepPickLine pick) =>
        new(
            pick.Id,
            pick.SalesOrderId,
            pick.SalesOrderLineId,
            pick.MaterialId,
            pick.SuggestedLocationId,
            pick.SuggestedLotId,
            pick.Quantity,
            pick.ConfirmedQuantity,
            pick.ConfirmedUtc);

    private async Task<string> NextDocumentAsync(
        string type,
        string prefix,
        CancellationToken cancellationToken)
    {
        var lockKey = $"document-number:{type}";
        await _db.Database.ExecuteSqlInterpolatedAsync(
            $"SELECT pg_advisory_xact_lock(hashtextextended({lockKey}, 0))",
            cancellationToken);
        var range = await _db.DocumentNumberRanges
            .SingleOrDefaultAsync(value => value.DocumentType == type, cancellationToken);
        if (range is null)
        {
            range = new DocumentNumberRange(type, prefix);
            _db.DocumentNumberRanges.Add(range);
        }

        var number = range.TakeNext();
        await _db.SaveChangesAsync(cancellationToken);
        return number;
    }

    private async Task<InvoiceSeries> LockInvoiceSeriesAsync(
        string seriesCode,
        CancellationToken cancellationToken)
    {
        var normalized = seriesCode.Trim().ToUpperInvariant();
        // Row lock first; then load via EF (works if the series is already tracked).
        var locked = await _db.Database.ExecuteSqlInterpolatedAsync(
            $"SELECT 1 FROM invoice_series WHERE code = {normalized} FOR UPDATE",
            cancellationToken);
        _ = locked;
        var series = await _db.InvoiceSeries
            .SingleOrDefaultAsync(value => value.Code == normalized, cancellationToken);
        if (series is null)
        {
            throw new LogisticsException(
                LogisticsErrorKind.Validation,
                "AAA-INV-SERIES",
                "La serie de facturación no existe; debe crearse antes de emitir.");
        }

        return series;
    }

    private async Task<string?> LatestSifHashInSeriesAsync(
        string seriesCode,
        CancellationToken cancellationToken) =>
        await _db.Invoices.AsNoTracking()
            .Where(value => value.SeriesCode == seriesCode)
            .OrderByDescending(value => value.Number)
            .ThenByDescending(value => value.CreatedUtc)
            .Select(value => value.SifHash)
            .FirstOrDefaultAsync(cancellationToken);

    private async Task<IdempotencyStart<T>> BeginIdempotencyAsync<T>(
        string commandType,
        string key,
        object request,
        CancellationToken cancellationToken)
        where T : class
    {
        if (string.IsNullOrWhiteSpace(key) || key.Length > 200)
        {
            throw new LogisticsException(
                LogisticsErrorKind.Validation,
                "AAA-IDEMPOTENCY-0001",
                "Idempotency-Key es obligatorio y admite hasta 200 caracteres.");
        }

        var requestJson = JsonSerializer.Serialize(request, IdempotencyJsonOptions);
        var requestHash = Convert.ToHexStringLower(
            SHA256.HashData(Encoding.UTF8.GetBytes(requestJson)));
        var scopedKey = string.Create(
            CultureInfo.InvariantCulture,
            $"{_requestContext.UserId:N}:{key.Trim()}");
        if (scopedKey.Length > 200)
        {
            throw new LogisticsException(
                LogisticsErrorKind.Validation,
                "AAA-IDEMPOTENCY-0001",
                "Idempotency-Key es demasiado largo tras el ámbito de usuario.");
        }

        var lockKey = $"idempotency:{commandType}:{scopedKey}";
        await _db.Database.ExecuteSqlInterpolatedAsync(
            $"SELECT pg_advisory_xact_lock(hashtextextended({lockKey}, 0))",
            cancellationToken);
        var existing = await _db.IdempotencyRecords
            .SingleOrDefaultAsync(
                value =>
                    value.CommandType == commandType
                    && value.Key == scopedKey,
                cancellationToken);
        if (existing is not null)
        {
            if (!string.Equals(
                    existing.RequestHash,
                    requestHash,
                    StringComparison.Ordinal))
            {
                throw new LogisticsException(
                    LogisticsErrorKind.Conflict,
                    "AAA-IDEMPOTENCY-0002",
                    "La clave idempotente ya se usó con otra petición.");
            }

            if (existing.Status != IdempotencyStatus.Completed
                || existing.ResultJson is null)
            {
                throw new LogisticsException(
                    LogisticsErrorKind.Conflict,
                    "AAA-IDEMPOTENCY-0003",
                    "La operación idempotente anterior no está completa.");
            }

            var result = JsonSerializer.Deserialize<T>(
                existing.ResultJson,
                IdempotencyJsonOptions)
                ?? throw new InvalidOperationException(
                    "El resultado idempotente guardado no es válido.");
            return new IdempotencyStart<T>(existing, result);
        }

        var record = new IdempotencyRecord(
            commandType,
            scopedKey,
            requestHash,
            _clock.UtcNow);
        _db.IdempotencyRecords.Add(record);
        return new IdempotencyStart<T>(record, null);
    }

    private static string ComputeSifHash(
        string series,
        int number,
        string taxId,
        decimal total,
        string? previous)
    {
        var payload = string.Create(
            CultureInfo.InvariantCulture,
            $"{series}|{number}|{taxId}|{total:0.000000}|{previous}");
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(payload));
        return Convert.ToHexStringLower(hash);
    }

    private sealed record IdempotencyStart<T>(
        IdempotencyRecord Record,
        T? Result)
        where T : class;

    private static LocationNodeView ToLocation(LocationNode node) =>
        new(
            node.Id,
            node.WarehouseId,
            node.ParentId,
            node.Code,
            node.Name,
            node.Kind.ToString(),
            node.IsActive,
            node.LifecycleStatus.ToString());

    private static CarrierView ToCarrier(Carrier carrier) =>
        new(
            carrier.Id,
            carrier.Code,
            carrier.Name,
            carrier.TaxId,
            carrier.Phone,
            carrier.IsActive);

    private static HandlingUnitView ToHandlingUnit(HandlingUnit unit) =>
        new(
            unit.Id,
            unit.Sscc,
            unit.SalesOrderId,
            unit.DeliveryId,
            unit.PackageCount,
            unit.CreatedUtc);

    private static InvoiceView ToInvoice(
        Invoice invoice,
        IReadOnlyCollection<InvoiceLineView>? lines = null) =>
        new(
            invoice.Id,
            invoice.DocumentNumber,
            invoice.Kind.ToString(),
            invoice.Status.ToString(),
            invoice.CustomerId,
            invoice.SalesOrderId,
            invoice.NetAmount,
            invoice.TaxRate,
            invoice.TaxAmount,
            invoice.TotalAmount,
            invoice.SifHash,
            invoice.PreviousSifHash,
            invoice.IssueDate,
            lines ?? []);

    private static MaterialDeletionRequestView ToDeletion(MaterialDeletionRequest request) =>
        new(
            request.Id,
            request.MaterialId,
            request.RequestedByUserId,
            request.Reason,
            request.HasStock,
            request.Status.ToString(),
            request.RequestedUtc);
}
