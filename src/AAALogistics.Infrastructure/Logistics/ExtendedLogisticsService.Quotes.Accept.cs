using AAALogistics.Application.Logistics;
using AAALogistics.Domain.Sales;
using Microsoft.EntityFrameworkCore;

namespace AAALogistics.Infrastructure.Logistics;

public sealed partial class ExtendedLogisticsService
{
    public async Task<QuoteView> AcceptQuoteAsync(
        Guid quoteId,
        string idempotencyKey,
        CancellationToken cancellationToken = default)
    {
        await using var transaction =
            await _db.Database.BeginTransactionAsync(cancellationToken);
        await _rlsSession.ApplyAsync(cancellationToken);

        var idempotency = await BeginIdempotencyAsync<QuoteView>(
            nameof(AcceptQuoteAsync),
            idempotencyKey,
            new { quoteId },
            cancellationToken);
        if (idempotency.Result is not null)
        {
            await transaction.CommitAsync(cancellationToken);
            return idempotency.Result;
        }

        await _db.Database.ExecuteSqlInterpolatedAsync(
            $"SELECT 1 FROM quotes WHERE id = {quoteId} FOR UPDATE",
            cancellationToken);

        var quote = await _db.Quotes.SingleOrDefaultAsync(
            value => value.Id == quoteId,
            cancellationToken)
            ?? throw new LogisticsException(
                LogisticsErrorKind.NotFound,
                "AAA-QUOTE-0006",
                "El presupuesto no existe.");

        await EnsureWarehousesInScopeAsync([quote.DefaultWarehouseId], cancellationToken);

        var lines = await _db.QuoteLines
            .Where(value => value.QuoteId == quote.Id)
            .ToListAsync(cancellationToken);
        if (lines.Count == 0)
        {
            throw new LogisticsException(
                LogisticsErrorKind.Validation,
                "AAA-QUOTE-0005",
                "El presupuesto no tiene líneas.");
        }

        if (quote.Status == QuoteStatus.Accepted)
        {
            var existingView = ToQuoteView(quote, lines);
            idempotency.Record.Complete(
                System.Text.Json.JsonSerializer.Serialize(existingView, IdempotencyJsonOptions),
                _clock.UtcNow);
            await _db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return existingView;
        }

        var customer = await _db.Customers.SingleAsync(
            value => value.Id == quote.CustomerId,
            cancellationToken);
        var materials = await _db.Materials
            .Where(value => lines.Select(line => line.MaterialId).Contains(value.Id))
            .ToDictionaryAsync(value => value.Id, cancellationToken);
        var unitIds = materials.Values.Select(value => value.UnitId).Distinct().ToArray();
        var units = await _db.UnitsOfMeasure.AsNoTracking()
            .Where(value => unitIds.Contains(value.Id))
            .ToDictionaryAsync(value => value.Id, cancellationToken);

        var soNumber = await NextDocumentAsync("SALES_ORDER", "SO", cancellationToken);
        var order = new SalesOrder(
            soNumber,
            quote.CustomerId,
            quote.DefaultWarehouseId,
            quote.ValidUntil,
            quote.Currency,
            customer.AddressLine1,
            customer.AddressLine2,
            customer.City,
            customer.Region,
            customer.PostalCode,
            customer.CountryCode,
            _clock.UtcNow,
            quote.Number);
        var soLines = lines.Select(line =>
        {
            var material = materials[line.MaterialId];
            var unitCode = units.TryGetValue(material.UnitId, out var unit)
                ? unit.Code
                : "UN";
            return new SalesOrderLine(
                order.Id,
                material.Id,
                line.Quantity,
                line.UnitPrice,
                quote.Currency,
                unitCode);
        }).ToArray();

        _db.SalesOrders.Add(order);
        _db.SalesOrderLines.AddRange(soLines);
        quote.MarkAccepted(order.Id);
        var view = ToQuoteView(quote, lines);
        idempotency.Record.Complete(
            System.Text.Json.JsonSerializer.Serialize(view, IdempotencyJsonOptions),
            _clock.UtcNow);
        await _db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return view;
    }
}
