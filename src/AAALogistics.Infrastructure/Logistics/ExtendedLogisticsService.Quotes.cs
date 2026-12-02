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
    public async Task<QuoteView> CreateQuoteAsync(
        CreateQuoteCommand command,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(command);
        if (command.Lines.Count == 0)
        {
            throw new LogisticsException(
                LogisticsErrorKind.Validation,
                "AAA-QUOTE-0001",
                "El presupuesto debe contener al menos una línea.");
        }

        var customer = await _db.Customers.SingleOrDefaultAsync(
            value => value.Id == command.CustomerId && value.IsActive,
            cancellationToken)
            ?? throw new LogisticsException(
                LogisticsErrorKind.NotFound,
                "AAA-QUOTE-0002",
                "El cliente no existe o no está activo.");
        var warehouse = await _db.Warehouses.SingleOrDefaultAsync(
            value => value.Id == command.DefaultWarehouseId,
            cancellationToken)
            ?? throw new LogisticsException(
                LogisticsErrorKind.NotFound,
                "AAA-QUOTE-0003",
                "El almacén indicado no existe.");
        if (warehouse.DeletedAtUtc is not null || !warehouse.IsActive)
        {
            throw new LogisticsException(
                LogisticsErrorKind.Conflict,
                "AAA-WH-0019",
                "El almacén está desactivado o eliminado; no se puede usar en presupuestos.");
        }

        var materialIds = command.Lines.Select(line => line.MaterialId).Distinct().ToArray();
        var materials = await _db.Materials.AsNoTracking()
            .Where(value => materialIds.Contains(value.Id))
            .ToDictionaryAsync(value => value.Id, cancellationToken);
        if (materials.Count != materialIds.Length)
        {
            throw new LogisticsException(
                LogisticsErrorKind.Validation,
                "AAA-QUOTE-0004",
                "Uno o más materiales no existen.");
        }

        var number = await NextDocumentAsync("QUOTE", "QT", cancellationToken);
        var today = DateOnly.FromDateTime(_clock.UtcNow.UtcDateTime);
        var quote = new Quote(
            number,
            command.CustomerId,
            command.DefaultWarehouseId,
            today,
            command.ValidUntil < today ? today.AddDays(30) : command.ValidUntil,
            string.IsNullOrWhiteSpace(command.Currency) ? "EUR" : command.Currency,
            command.TaxRate,
            _clock.UtcNow);
        quote.SetNotes(command.Notes);
        var lines = command.Lines.Select(line =>
        {
            var material = materials[line.MaterialId];
            var description = string.IsNullOrWhiteSpace(material.DisplayName)
                ? material.Code
                : $"{material.Code} — {material.DisplayName}";
            return new QuoteLine(
                quote.Id,
                material.Id,
                description,
                line.Quantity,
                line.UnitPrice,
                command.TaxRate);
        }).ToArray();
        quote.RecalculateTotals(lines);
        _db.Quotes.Add(quote);
        _db.QuoteLines.AddRange(lines);
        await _db.SaveChangesAsync(cancellationToken);
        _ = customer;
        return ToQuoteView(quote, lines);
    }

    public async Task<IReadOnlyCollection<QuoteView>> ListQuotesAsync(
        CancellationToken cancellationToken = default)
    {
        await ExpireQuotesAsync(cancellationToken);
        var quotes = await _db.Quotes.AsNoTracking()
            .OrderByDescending(value => value.CreatedUtc)
            .Take(200)
            .ToListAsync(cancellationToken);
        var ids = quotes.Select(value => value.Id).ToArray();
        var lines = await _db.QuoteLines.AsNoTracking()
            .Where(value => ids.Contains(value.QuoteId))
            .ToListAsync(cancellationToken);
        var byQuote = lines.GroupBy(value => value.QuoteId)
            .ToDictionary(group => group.Key, group => group.ToArray());
        return quotes.Select(quote =>
            ToQuoteView(
                quote,
                byQuote.TryGetValue(quote.Id, out var rows) ? rows : [])).ToArray();
    }

    public async Task<QuoteView> SendQuoteAsync(
        Guid quoteId,
        CancellationToken cancellationToken = default)
    {
        var quote = await LoadQuoteAsync(quoteId, cancellationToken);
        quote.MarkSent();
        await _db.SaveChangesAsync(cancellationToken);
        var lines = await _db.QuoteLines.AsNoTracking()
            .Where(value => value.QuoteId == quote.Id)
            .ToListAsync(cancellationToken);
        return ToQuoteView(quote, lines);
    }

    public async Task<QuoteView> RejectQuoteAsync(
        Guid quoteId,
        CancellationToken cancellationToken = default)
    {
        var quote = await LoadQuoteAsync(quoteId, cancellationToken);
        quote.MarkRejected();
        await _db.SaveChangesAsync(cancellationToken);
        var lines = await _db.QuoteLines.AsNoTracking()
            .Where(value => value.QuoteId == quote.Id)
            .ToListAsync(cancellationToken);
        return ToQuoteView(quote, lines);
    }

    public async Task<QuoteView> AcceptQuoteAsync(
        Guid quoteId,
        CancellationToken cancellationToken = default)
    {
        var quote = await LoadQuoteAsync(quoteId, cancellationToken);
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
        await _db.SaveChangesAsync(cancellationToken);
        return ToQuoteView(quote, lines);
    }

    public async Task<byte[]> RenderQuotePdfAsync(
        Guid quoteId,
        CancellationToken cancellationToken = default)
    {
        await ExpireQuotesAsync(cancellationToken);
        var quote = await _db.Quotes.AsNoTracking()
            .SingleOrDefaultAsync(value => value.Id == quoteId, cancellationToken)
            ?? throw new LogisticsException(
                LogisticsErrorKind.NotFound,
                "AAA-QUOTE-0006",
                "Presupuesto no encontrado.");
        var lines = await _db.QuoteLines.AsNoTracking()
            .Where(value => value.QuoteId == quoteId)
            .ToListAsync(cancellationToken);
        var customer = await _db.Customers.AsNoTracking()
            .SingleOrDefaultAsync(value => value.Id == quote.CustomerId, cancellationToken);
        var issuer = await _db.IssuerFiscalProfiles.AsNoTracking()
            .OrderBy(value => value.LegalName)
            .FirstOrDefaultAsync(cancellationToken);
        var contentRoot = Path.GetFullPath(_hostEnvironment.ContentRootPath);
        var footerImage = await TryLoadIssuerPngAsync(
            issuer?.SignaturePngRelativePath ?? issuer?.SealPngRelativePath,
            contentRoot,
            cancellationToken);

        var model = CommercialPdf.Create(
            issuer,
            "PRESUPUESTO",
            quote.Number,
            [
                $"Estado: {quote.Status}",
                $"Fecha: {quote.IssueDate:yyyy-MM-dd}",
                $"Válido hasta: {quote.ValidUntil:yyyy-MM-dd}",
                $"Moneda: {quote.Currency}",
            ],
            "Cliente",
            [
                customer is null
                    ? $"Cliente Id {quote.CustomerId:D}"
                    : $"{customer.Name}  NIF {customer.TaxId}",
                customer is null
                    ? string.Empty
                    : $"{customer.AddressLine1}, {customer.PostalCode} {customer.City}",
            ],
            lines.Select(line =>
                new CommercialLineRow(
                    line.Description,
                    line.Quantity.ToString("0.##", CultureInfo.InvariantCulture),
                    line.UnitPrice.ToString("0.00", CultureInfo.InvariantCulture),
                    line.TaxRate.ToString("0.##", CultureInfo.InvariantCulture),
                    line.NetAmount.ToString("0.00", CultureInfo.InvariantCulture))),
            [
                $"Base {quote.NetAmount.ToString("0.00", CultureInfo.InvariantCulture)} {quote.Currency}",
                $"IVA {quote.TaxRate.ToString("0.##", CultureInfo.InvariantCulture)}%  {quote.TaxAmount.ToString("0.00", CultureInfo.InvariantCulture)} {quote.Currency}",
                $"TOTAL {quote.TotalAmount.ToString("0.00", CultureInfo.InvariantCulture)} {quote.Currency}",
            ],
            [
                "Este presupuesto no es una factura.",
                string.IsNullOrWhiteSpace(quote.Notes) ? "Sin notas." : quote.Notes!,
                footerImage is null ? "[Espacio para sello / firma]" : "Sello / firma incrustado.",
            ],
            brandDisplayName: await BrandNameAsync(cancellationToken));
        return CommercialPdf.Render(model, footerImage ?? await BrandLogoPngAsync(cancellationToken));
    }

}
