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
    public async Task<InvoiceView> IssueInvoiceAsync(
        IssueInvoiceCommand command,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(command);
        var lines = command.Lines.ToArray();
        if (lines.Length == 0)
        {
            throw new LogisticsException(
                LogisticsErrorKind.Validation,
                "AAA-INV-0002",
                "La factura requiere líneas.");
        }

        await using var transaction =
            await _db.Database.BeginTransactionAsync(cancellationToken);
        await _rlsSession.ApplyAsync(cancellationToken);
        var idempotency = await BeginIdempotencyAsync<InvoiceView>(
            nameof(IssueInvoiceAsync),
            command.IdempotencyKey,
            command,
            cancellationToken);
        if (idempotency.Result is not null)
        {
            await transaction.CommitAsync(cancellationToken);
            return idempotency.Result;
        }

        var customer = await _db.Customers.SingleOrDefaultAsync(
            value => value.Id == command.CustomerId,
            cancellationToken)
            ?? throw new LogisticsException(
                LogisticsErrorKind.NotFound,
                "AAA-INV-0001",
                "Cliente no encontrado.");

        var series = await LockInvoiceSeriesAsync(
            command.SeriesCode,
            cancellationToken);

        var sourceCurrency = "EUR";
        if (command.SalesOrderId is Guid salesOrderId)
        {
            var salesOrder = await _db.SalesOrders.AsNoTracking()
                .SingleOrDefaultAsync(value => value.Id == salesOrderId, cancellationToken);
            if (salesOrder is not null && !string.IsNullOrWhiteSpace(salesOrder.Currency))
            {
                sourceCurrency = salesOrder.Currency;
            }
        }

        var invoiceCurrency = "EUR";
        if (_requestContext.CompanyId is Guid companyId)
        {
            var company = await _db.Companies.AsNoTracking()
                .SingleOrDefaultAsync(value => value.Id == companyId, cancellationToken);
            if (company is not null && !string.IsNullOrWhiteSpace(company.Currency))
            {
                invoiceCurrency = company.Currency;
            }
        }

        var fxRate = 1m;
        if (!string.Equals(sourceCurrency, invoiceCurrency, StringComparison.OrdinalIgnoreCase))
        {
            var fx = await _industrial.ConvertFxAsync(
                sourceCurrency,
                invoiceCurrency,
                1m,
                DateOnly.FromDateTime(_clock.UtcNow.UtcDateTime),
                cancellationToken);
            fxRate = fx.Rate;
        }

        var convertedLines = lines
            .Select(line =>
            {
                var unitPrice = decimal.Round(line.UnitPrice * fxRate, 6);
                var lineNet = decimal.Round(line.Quantity * unitPrice, 6);
                return (line.Description, line.Quantity, UnitPrice: unitPrice, LineNet: lineNet);
            })
            .ToArray();
        var net = convertedLines.Sum(line => line.LineNet);
        var tax = decimal.Round(net * command.TaxRate / 100m, 6);
        var total = net + tax;
        var number = series.AllocateNext();
        var previous = await LatestSifHashInSeriesAsync(series.Code, cancellationToken);
        var sif = ComputeSifHash(
            series.Code,
            number,
            customer.TaxId,
            total,
            previous);
        var invoice = new Invoice(
            series.Code,
            number,
            InvoiceKind.Ordinary,
            customer.Id,
            command.SalesOrderId,
            null,
            customer.TaxId,
            customer.Name,
            $"{customer.AddressLine1}, {customer.PostalCode} {customer.City}",
            invoiceCurrency,
            net,
            command.TaxRate,
            tax,
            total,
            DateOnly.FromDateTime(_clock.UtcNow.UtcDateTime),
            DateOnly.FromDateTime(_clock.UtcNow.UtcDateTime),
            _clock.UtcNow,
            sif,
            previous);
        _db.Invoices.Add(invoice);
        var issuedLines = new List<InvoiceLineView>(convertedLines.Length);
        foreach (var line in convertedLines)
        {
            var lineTax = decimal.Round(line.LineNet * command.TaxRate / 100m, 6);
            _db.InvoiceLines.Add(
                new InvoiceLine(
                    invoice.Id,
                    line.Description,
                    line.Quantity,
                    line.UnitPrice,
                    command.TaxRate,
                    line.LineNet,
                    lineTax));
            issuedLines.Add(new InvoiceLineView(line.Description, line.Quantity, line.UnitPrice));
        }

        var view = ToInvoice(invoice, issuedLines);
        idempotency.Record.Complete(
            JsonSerializer.Serialize(view, IdempotencyJsonOptions),
            _clock.UtcNow);
        await _db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        await _verifactuSubmitter.SubmitAsync(invoice.Id, cancellationToken);
        return view;
    }

    public async Task<InvoiceView> RectifyInvoiceAsync(
        Guid invoiceId,
        string reason,
        string idempotencyKey,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(reason))
        {
            throw new LogisticsException(
                LogisticsErrorKind.Validation,
                "AAA-INV-0005",
                "El motivo de rectificación es obligatorio.");
        }

        var normalizedReason = reason.Trim();
        await using var transaction =
            await _db.Database.BeginTransactionAsync(cancellationToken);
        await _rlsSession.ApplyAsync(cancellationToken);
        var idempotencyPayload = new { invoiceId, reason = normalizedReason };
        var idempotency = await BeginIdempotencyAsync<InvoiceView>(
            nameof(RectifyInvoiceAsync),
            idempotencyKey,
            idempotencyPayload,
            cancellationToken);
        if (idempotency.Result is not null)
        {
            await transaction.CommitAsync(cancellationToken);
            return idempotency.Result;
        }

        var original = await _db.Invoices.SingleOrDefaultAsync(
            value => value.Id == invoiceId,
            cancellationToken)
            ?? throw new LogisticsException(
                LogisticsErrorKind.NotFound,
                "AAA-INV-0003",
                "Factura no encontrada.");
        if (original.Status == InvoiceStatus.Rectified)
        {
            throw new LogisticsException(
                LogisticsErrorKind.Conflict,
                "AAA-INV-0004",
                "La factura ya está rectificada.");
        }

        try
        {
            original.MarkRectified();
        }
        catch (InvalidOperationException exception)
        {
            throw new LogisticsException(
                LogisticsErrorKind.Conflict,
                "AAA-INV-0004",
                exception.Message);
        }

        var seriesCode = "R" + original.SeriesCode;
        var series = await LockInvoiceSeriesAsync(seriesCode, cancellationToken);
        var originalLines = await _db.InvoiceLines
            .Where(value => value.InvoiceId == original.Id)
            .OrderBy(value => value.Id)
            .ToListAsync(cancellationToken);

        var number = series.AllocateNext();
        var previous = await LatestSifHashInSeriesAsync(series.Code, cancellationToken);
        var sif = ComputeSifHash(
            series.Code,
            number,
            original.CustomerTaxId,
            -original.TotalAmount,
            previous);
        var rect = new Invoice(
            series.Code,
            number,
            InvoiceKind.Rectifying,
            original.CustomerId,
            original.SalesOrderId,
            original.Id,
            original.CustomerTaxId,
            original.CustomerName,
            original.CustomerAddress,
            original.Currency,
            -original.NetAmount,
            original.TaxRate,
            -original.TaxAmount,
            -original.TotalAmount,
            DateOnly.FromDateTime(_clock.UtcNow.UtcDateTime),
            original.OperationDate,
            _clock.UtcNow,
            sif,
            previous);
        _db.Invoices.Add(rect);

        if (originalLines.Count == 0)
        {
            _db.InvoiceLines.Add(
                new InvoiceLine(
                    rect.Id,
                    $"Rectificativa: {normalizedReason}",
                    -1m,
                    original.NetAmount,
                    original.TaxRate,
                    -original.NetAmount,
                    -original.TaxAmount));
        }
        else
        {
            _db.InvoiceLines.Add(
                new InvoiceLine(
                    rect.Id,
                    $"Motivo rectificación: {normalizedReason}",
                    0m,
                    0m,
                    original.TaxRate,
                    0m,
                    0m));
            foreach (var line in originalLines)
            {
                _db.InvoiceLines.Add(
                    new InvoiceLine(
                        rect.Id,
                        line.Description,
                        -line.Quantity,
                        line.UnitPrice,
                        line.TaxRate,
                        -line.NetAmount,
                        -line.TaxAmount));
            }
        }

        IReadOnlyCollection<InvoiceLineView> rectLines = originalLines.Count == 0
            ? [new InvoiceLineView($"Rectificativa: {normalizedReason}", -1m, original.NetAmount)]
            : originalLines
                .Select(line => new InvoiceLineView(line.Description, -line.Quantity, line.UnitPrice))
                .ToArray();
        var view = ToInvoice(rect, rectLines);
        idempotency.Record.Complete(
            JsonSerializer.Serialize(view, IdempotencyJsonOptions),
            _clock.UtcNow);
        await _db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return view;
    }

    public async Task<IReadOnlyCollection<InvoiceView>> ListInvoicesAsync(
        CancellationToken cancellationToken = default,
        Guid? customerId = null)
    {
        await using var transaction =
            await _db.Database.BeginTransactionAsync(cancellationToken);
        await _rlsSession.ApplyAsync(cancellationToken);
        var query = _db.Invoices.AsNoTracking().AsQueryable();
        if (customerId is not null)
        {
            query = query.Where(value => value.CustomerId == customerId.Value);
        }

        var rows = await query
            .OrderByDescending(value => value.CreatedUtc)
            .Take(200)
            .ToListAsync(cancellationToken);
        var invoiceIds = rows.Select(value => value.Id).ToArray();
        var lineRows = invoiceIds.Length == 0
            ? []
            : await _db.InvoiceLines.AsNoTracking()
                .Where(value => invoiceIds.Contains(value.InvoiceId))
                .OrderBy(value => value.Description)
                .ToListAsync(cancellationToken);
        var linesByInvoice = lineRows
            .GroupBy(value => value.InvoiceId)
            .ToDictionary(
                group => group.Key,
                group => (IReadOnlyCollection<InvoiceLineView>)group
                    .Select(line => new InvoiceLineView(
                        line.Description,
                        line.Quantity,
                        line.UnitPrice))
                    .ToArray());
        await transaction.CommitAsync(cancellationToken);
        return rows.Select(invoice => ToInvoice(
                invoice,
                linesByInvoice.TryGetValue(invoice.Id, out var lines) ? lines : []))
            .ToArray();
    }

    public async Task EnsureInvoiceForCustomerAsync(
        Guid invoiceId,
        Guid customerId,
        CancellationToken cancellationToken = default)
    {
        await using var transaction =
            await _db.Database.BeginTransactionAsync(cancellationToken);
        await _rlsSession.ApplyAsync(cancellationToken);
        var visible = await _db.Invoices.AsNoTracking().AnyAsync(
            value => value.Id == invoiceId && value.CustomerId == customerId,
            cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        if (!visible)
        {
            throw new LogisticsException(
                LogisticsErrorKind.NotFound,
                "AAA-PORTAL-0022",
                "Factura no encontrada.");
        }
    }

    public async Task<byte[]> RenderInvoicePdfAsync(
        Guid invoiceId,
        CancellationToken cancellationToken = default)
    {
        await using var transaction =
            await _db.Database.BeginTransactionAsync(cancellationToken);
        await _rlsSession.ApplyAsync(cancellationToken);
        var invoice = await _db.Invoices.AsNoTracking()
            .SingleOrDefaultAsync(value => value.Id == invoiceId, cancellationToken)
            ?? throw new LogisticsException(
                LogisticsErrorKind.NotFound,
                "AAA-INV-0003",
                "Factura no encontrada.");
        var lines = await _db.InvoiceLines.AsNoTracking()
            .Where(value => value.InvoiceId == invoiceId)
            .OrderBy(value => value.Description)
            .ToListAsync(cancellationToken);
        var issuer = await _db.IssuerFiscalProfiles.AsNoTracking()
            .OrderBy(value => value.LegalName)
            .FirstOrDefaultAsync(cancellationToken);
        string? salesOrderNumber = null;
        if (invoice.SalesOrderId is Guid linkedSalesOrderId)
        {
            salesOrderNumber = await _db.SalesOrders.AsNoTracking()
                .Where(value => value.Id == linkedSalesOrderId)
                .Select(value => value.Number)
                .FirstOrDefaultAsync(cancellationToken);
        }

        var qrPayload = $"VERIFACTU:{invoice.SifHash}";
        var contentRoot = Path.GetFullPath(_hostEnvironment.ContentRootPath);
        var signaturePath = issuer?.SignaturePngRelativePath ?? "seals/issuer-signature.png";
        var footerImage = await TryLoadIssuerPngAsync(
            signaturePath,
            contentRoot,
            cancellationToken);
        // 0 = Firma, 1 = Sello (cajas del pie de factura).
        var signatureImageBoxIndex = 0;
        var imageNote = footerImage is not null
            ? $"Firma PNG: {signaturePath}"
            : null;
        if (footerImage is null)
        {
            footerImage = await TryLoadIssuerPngAsync(
                issuer?.SealPngRelativePath,
                contentRoot,
                cancellationToken);
            if (footerImage is not null)
            {
                signatureImageBoxIndex = 1;
                imageNote = $"Sello PNG: {issuer!.SealPngRelativePath}";
            }
        }

        if (footerImage is null)
        {
            footerImage = await TryLoadIssuerPngAsync(
                issuer?.LogoPngRelativePath,
                contentRoot,
                cancellationToken);
            if (footerImage is not null)
            {
                signatureImageBoxIndex = 1;
                imageNote = $"Logo PNG: {issuer!.LogoPngRelativePath}";
            }
        }

        imageNote ??= "[Espacio para sello / firma del emisor]";

        var irpfPercent = issuer?.IrpfPercent ?? 0m;
        var irpfAmount = irpfPercent <= 0
            ? 0m
            : Math.Round(
                invoice.NetAmount * irpfPercent / 100m,
                2,
                MidpointRounding.AwayFromZero);
        var totalDue = invoice.TotalAmount - irpfAmount;
        var dueDate = issuer is { PaymentDueDays: > 0 }
            ? invoice.IssueDate.AddDays(issuer.PaymentDueDays)
            : (DateOnly?)null;

        var meta = new List<string>
        {
            $"Tipo: {invoice.Kind}",
            $"Fecha expedición: {invoice.IssueDate:yyyy-MM-dd}",
        };
        if (invoice.OperationDate != invoice.IssueDate)
        {
            meta.Add($"Fecha operación: {invoice.OperationDate:yyyy-MM-dd}");
        }

        if (dueDate is { } vencimiento)
        {
            meta.Add($"Vencimiento: {vencimiento:yyyy-MM-dd}");
        }

        if (!string.IsNullOrWhiteSpace(salesOrderNumber))
        {
            meta.Add($"Pedido venta: {salesOrderNumber}");
        }

        var commercialLines = lines.Select(line =>
            new CommercialLineRow(
                line.Description,
                line.Quantity.ToString("0.##", CultureInfo.InvariantCulture),
                line.UnitPrice.ToString("0.00", CultureInfo.InvariantCulture),
                line.TaxRate.ToString("0.##", CultureInfo.InvariantCulture),
                line.NetAmount.ToString("0.00", CultureInfo.InvariantCulture))).ToArray();
        if (commercialLines.Length == 0)
        {
            commercialLines =
            [
                new CommercialLineRow("(Sin líneas detalladas)", "—", "—", "—", "—"),
            ];
        }

        var totals = new List<string>
        {
            $"Base imponible {invoice.NetAmount.ToString("0.00", CultureInfo.InvariantCulture)} {invoice.Currency}",
            $"IVA {invoice.TaxRate.ToString("0.##", CultureInfo.InvariantCulture)}%  {invoice.TaxAmount.ToString("0.00", CultureInfo.InvariantCulture)} {invoice.Currency}",
        };
        if (irpfPercent > 0)
        {
            totals.Add(
                $"IRPF {irpfPercent.ToString("0.##", CultureInfo.InvariantCulture)}%  -{irpfAmount.ToString("0.00", CultureInfo.InvariantCulture)} {invoice.Currency}");
        }

        totals.Add(
            $"TOTAL {(irpfPercent > 0 ? "A PAGAR " : string.Empty)}" +
            $"{totalDue.ToString("0.00", CultureInfo.InvariantCulture)} {invoice.Currency}");

        var model = CommercialPdf.Create(
            issuer,
            "FACTURA",
            invoice.DocumentNumber,
            meta,
            "Facturar a",
            [$"{invoice.CustomerName}  CIF/NIF {invoice.CustomerTaxId}", invoice.CustomerAddress],
            commercialLines,
            totals,
            [
                issuer?.LegalFooterText ?? IssuerFiscalProfile.DefaultLegalFooter,
                $"SIF {invoice.SifHash} · Prev {invoice.PreviousSifHash ?? "—"}",
                $"Verifactu {issuer?.VerifactuMode ?? "LocalChain"} · QR escaneable",
                imageNote,
            ],
            qrPayload: qrPayload,
            brandDisplayName: await BrandNameAsync(cancellationToken),
            signatureBoxLabels: ["Firma", "Sello"],
            signatureImageBoxIndex: signatureImageBoxIndex);
        await transaction.CommitAsync(cancellationToken);
        return CommercialPdf.Render(model, footerImage ?? await BrandLogoPngAsync(cancellationToken));
    }

    public async Task<IssuerFiscalProfile> UpsertIssuerAsync(
        UpsertIssuerCommand command,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(command);
        if (string.IsNullOrWhiteSpace(command.LegalName))
        {
            throw new LogisticsException(
                LogisticsErrorKind.Validation,
                "AAA-FAC-0012",
                "La razón social / nombre de empresa es obligatorio.");
        }

        if (string.IsNullOrWhiteSpace(command.TaxId))
        {
            throw new LogisticsException(
                LogisticsErrorKind.Validation,
                "AAA-FAC-0013",
                "El CIF/NIF del emisor es obligatorio.");
        }

        var previous = await _db.IssuerFiscalProfiles
            .AsNoTracking()
            .OrderBy(value => value.LegalName)
            .FirstOrDefaultAsync(cancellationToken);

        var existing = new IssuerFiscalProfile(
            command.LegalName,
            command.TaxId,
            command.AddressLine,
            command.City,
            command.PostalCode,
            command.CountryCode);
        existing.ApplyCompanyDetails(
            command.LegalName,
            command.TaxId,
            command.AddressLine,
            command.City,
            command.PostalCode,
            command.CountryCode,
            command.Phone,
            command.Email,
            command.Website,
            command.SignerName,
            command.SignerTitle,
            command.Iban,
            command.BankName,
            command.PaymentMethod,
            command.PaymentDueDays,
            command.LegalFooterText,
            command.IrpfPercent);

        var sealPath = await PersistIssuerPngAsync(
            command.SealPngRelativePath,
            command.SealPngBytes,
            defaultRelative: "seals/issuer-seal.png",
            previous?.SealPngRelativePath,
            cancellationToken);
        var signaturePath = await PersistIssuerPngAsync(
            command.SignaturePngRelativePath,
            command.SignaturePngBytes,
            defaultRelative: "seals/issuer-signature.png",
            previous?.SignaturePngRelativePath,
            cancellationToken);
        var logoPath = await PersistIssuerPngAsync(
            command.LogoPngRelativePath,
            command.LogoPngBytes,
            defaultRelative: "seals/issuer-logo.png",
            previous?.LogoPngRelativePath,
            cancellationToken);

        existing.SetSealPath(sealPath);
        existing.SetSignaturePath(signaturePath);
        existing.SetLogoPath(logoPath);
        if (!string.IsNullOrWhiteSpace(previous?.VerifactuMode))
        {
            existing.SetVerifactuMode(previous.VerifactuMode);
        }

        var all = await _db.IssuerFiscalProfiles.ToListAsync(cancellationToken);
        if (all.Count > 0)
        {
            _db.IssuerFiscalProfiles.RemoveRange(all);
        }

        _db.IssuerFiscalProfiles.Add(existing);
        await _db.SaveChangesAsync(cancellationToken);
        return existing;
    }

    private async Task<string?> PersistIssuerPngAsync(
        string? relativePath,
        byte[]? pngBytes,
        string defaultRelative,
        string? previousPath,
        CancellationToken cancellationToken)
    {
        var hasPath = !string.IsNullOrWhiteSpace(relativePath);
        var hasBytes = pngBytes is { Length: > 0 };
        if (!hasPath && !hasBytes)
        {
            return previousPath;
        }

        var relative = (hasPath ? relativePath! : defaultRelative)
            .Replace('\\', '/')
            .TrimStart('/');
        if (relative.Contains("..", StringComparison.Ordinal)
            || Path.IsPathRooted(relative)
            || !relative.StartsWith("seals/", StringComparison.OrdinalIgnoreCase)
            || relative.IndexOf('/', "seals/".Length) >= 0
            || !relative.EndsWith(".png", StringComparison.OrdinalIgnoreCase))
        {
            throw new LogisticsException(
                LogisticsErrorKind.Validation,
                "AAA-FAC-0010",
                "Ruta de imagen PNG inválida: use seals/<nombre>.png.");
        }

        if (!hasBytes)
        {
            return relative;
        }

        if (pngBytes!.Length > MaxSealPngBytes
            || !pngBytes.AsSpan().StartsWith(PngSignature))
        {
            throw new LogisticsException(
                LogisticsErrorKind.Validation,
                "AAA-FAC-0011",
                "La imagen debe ser un PNG de 512 KB como máximo.");
        }

        var contentRoot = Path.GetFullPath(_hostEnvironment.ContentRootPath);
        var fullPath = Path.GetFullPath(Path.Combine(contentRoot, relative));
        if (!fullPath.StartsWith(contentRoot, StringComparison.OrdinalIgnoreCase))
        {
            throw new LogisticsException(
                LogisticsErrorKind.Validation,
                "AAA-FAC-0010",
                "Ruta de imagen PNG fuera del content root.");
        }

        var directory = Path.GetDirectoryName(fullPath);
        if (!string.IsNullOrWhiteSpace(directory))
        {
            Directory.CreateDirectory(directory);
        }

        await File.WriteAllBytesAsync(fullPath, pngBytes, cancellationToken);
        return relative;
    }

    private static async Task<byte[]?> TryLoadIssuerPngAsync(
        string? relativePath,
        string contentRoot,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(relativePath))
        {
            return null;
        }

        var relative = relativePath.Replace('\\', '/').TrimStart('/');
        var fullPath = Path.GetFullPath(Path.Combine(contentRoot, relative));
        if (!fullPath.StartsWith(contentRoot, StringComparison.OrdinalIgnoreCase)
            || !File.Exists(fullPath))
        {
            return null;
        }

        return await File.ReadAllBytesAsync(fullPath, cancellationToken);
    }

    public async Task<MaterialDeletionRequestView> RequestMaterialDeletionAsync(
        Guid materialId,
        Guid requestedByUserId,
        string reason,
        CancellationToken cancellationToken = default)
    {
        _ = await _db.Materials.SingleOrDefaultAsync(
            value => value.Id == materialId,
            cancellationToken)
            ?? throw new LogisticsException(
                LogisticsErrorKind.NotFound,
                "AAA-MAT-0001",
                "Material no encontrado.");
        var hasStock = await _db.StockBalances.AnyAsync(
            value => value.MaterialId == materialId && value.Quantity > 0,
            cancellationToken);
        var request = new MaterialDeletionRequest(
            materialId,
            requestedByUserId,
            reason,
            hasStock,
            _clock.UtcNow);
        _db.MaterialDeletionRequests.Add(request);
        if (!hasStock)
        {
            var material = await _db.Materials.SingleAsync(
                value => value.Id == materialId,
                cancellationToken);
            material.Deactivate();
            var systemApprover = Guid.CreateVersion7();
            request.Approve(systemApprover, _clock.UtcNow);
        }

        await _db.SaveChangesAsync(cancellationToken);
        return ToDeletion(request);
    }

    public async Task ApproveMaterialDeletionAsync(
        Guid requestId,
        Guid approvedByUserId,
        CancellationToken cancellationToken = default)
    {
        var request = await _db.MaterialDeletionRequests.SingleOrDefaultAsync(
            value => value.Id == requestId,
            cancellationToken)
            ?? throw new LogisticsException(
                LogisticsErrorKind.NotFound,
                "AAA-MAT-0002",
                "Solicitud no encontrada.");
        request.Approve(approvedByUserId, _clock.UtcNow);
        var material = await _db.Materials.SingleAsync(
            value => value.Id == request.MaterialId,
            cancellationToken);
        material.Deactivate();
        await _db.SaveChangesAsync(cancellationToken);
    }

    public async Task RejectMaterialDeletionAsync(
        Guid requestId,
        Guid rejectedByUserId,
        CancellationToken cancellationToken = default)
    {
        var request = await _db.MaterialDeletionRequests.SingleOrDefaultAsync(
            value => value.Id == requestId,
            cancellationToken)
            ?? throw new LogisticsException(
                LogisticsErrorKind.NotFound,
                "AAA-MAT-0002",
                "Solicitud no encontrada.");
        request.Reject(rejectedByUserId, _clock.UtcNow);
        await _db.SaveChangesAsync(cancellationToken);
    }

    public async Task<IReadOnlyCollection<MaterialDeletionRequestView>> ListMaterialDeletionRequestsAsync(
        CancellationToken cancellationToken = default)
    {
        var rows = await _db.MaterialDeletionRequests.AsNoTracking()
            .OrderByDescending(value => value.RequestedUtc)
            .Take(100)
            .ToListAsync(cancellationToken);
        return rows.Select(ToDeletion).ToArray();
    }

    public async Task<IssuerFiscalProfile?> GetIssuerAsync(
        CancellationToken cancellationToken = default) =>
        await _db.IssuerFiscalProfiles.AsNoTracking()
            .OrderBy(value => value.LegalName)
            .FirstOrDefaultAsync(cancellationToken);

}
