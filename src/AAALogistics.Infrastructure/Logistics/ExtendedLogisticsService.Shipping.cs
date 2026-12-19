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
    public async Task<CarrierView> CreateCarrierAsync(
        CreateCarrierCommand command,
        CancellationToken cancellationToken = default)
    {
        var carrier = new Carrier(command.Code, command.Name, command.TaxId, command.Phone);
        _db.Carriers.Add(carrier);
        await _db.SaveChangesAsync(cancellationToken);
        return ToCarrier(carrier);
    }

    public async Task<IReadOnlyCollection<CarrierView>> ListCarriersAsync(
        CancellationToken cancellationToken = default)
    {
        var rows = await _db.Carriers.AsNoTracking()
            .OrderBy(value => value.Code)
            .ToListAsync(cancellationToken);
        return rows.Select(ToCarrier).ToArray();
    }

    public async Task<CmrView> CreateCmrAsync(
        CreateCmrCommand command,
        CancellationToken cancellationToken = default)
    {
        await using var transaction =
            await _db.Database.BeginTransactionAsync(cancellationToken);
        _ = await _db.Carriers.SingleOrDefaultAsync(
            value => value.Id == command.CarrierId,
            cancellationToken)
            ?? throw new LogisticsException(
                LogisticsErrorKind.NotFound,
                "AAA-CMR-0001",
                "El transportista no existe.");
        var number = await NextDocumentAsync("CMR", "CMR", cancellationToken);
        var packages = command.Packages;
        var huQuery = _db.HandlingUnits.AsQueryable();
        if (command.DeliveryId is Guid deliveryId)
        {
            huQuery = huQuery.Where(value => value.DeliveryId == deliveryId);
        }
        else
        {
            huQuery = huQuery.Where(value => value.SalesOrderId == command.SalesOrderId);
        }

        var huPackages = await huQuery.SumAsync(
            value => (int?)value.PackageCount,
            cancellationToken) ?? 0;
        if (huPackages > 0)
        {
            packages = huPackages;
        }

        var cmr = new CmrDocument(
            number,
            command.SalesOrderId,
            command.DeliveryId,
            command.CarrierId,
            command.VehiclePlate,
            packages,
            command.Remarks,
            _clock.UtcNow);
        _db.CmrDocuments.Add(cmr);
        await _db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return new CmrView(
            cmr.Id,
            cmr.Number,
            cmr.SalesOrderId,
            cmr.CarrierId,
            cmr.VehiclePlate,
            cmr.Packages,
            cmr.CreatedUtc);
    }

    public async Task<byte[]> RenderCmrPdfAsync(
        Guid cmrId,
        CancellationToken cancellationToken = default)
    {
        var cmr = await _db.CmrDocuments.AsNoTracking()
            .SingleOrDefaultAsync(value => value.Id == cmrId, cancellationToken)
            ?? throw new LogisticsException(
                LogisticsErrorKind.NotFound,
                "AAA-CMR-0002",
                "CMR no encontrado.");
        var carrier = await _db.Carriers.AsNoTracking()
            .SingleAsync(value => value.Id == cmr.CarrierId, cancellationToken);
        var issuer = await _db.IssuerFiscalProfiles.AsNoTracking()
            .OrderBy(value => value.LegalName)
            .FirstOrDefaultAsync(cancellationToken);
        byte[]? sealPng = null;
        var sealNote = "Documento para sello PNG del transportista/emisor.";
        if (!string.IsNullOrWhiteSpace(issuer?.SealPngRelativePath))
        {
            var relative = issuer.SealPngRelativePath.Replace('\\', '/').TrimStart('/');
            var contentRoot = Path.GetFullPath(_hostEnvironment.ContentRootPath);
            var fullPath = Path.GetFullPath(Path.Combine(contentRoot, relative));
            if (fullPath.StartsWith(contentRoot, StringComparison.OrdinalIgnoreCase)
                && File.Exists(fullPath))
            {
                sealPng = await File.ReadAllBytesAsync(fullPath, cancellationToken);
                sealNote = $"Sello PNG emisor: {relative}";
            }
        }

        var salesOrderNumber = await _db.SalesOrders.AsNoTracking()
            .Where(value => value.Id == cmr.SalesOrderId)
            .Select(value => value.Number)
            .FirstOrDefaultAsync(cancellationToken) ?? "—";
        var model = CommercialPdf.Create(
            issuer,
            "CMR",
            cmr.Number,
            [
                $"Pedido: {salesOrderNumber}",
                $"Fecha: {DateTimeOffset.UtcNow:yyyy-MM-dd}",
            ],
            "Transportista",
            [
                carrier.Name,
                $"Matrícula {cmr.VehiclePlate}",
                $"Bultos {cmr.Packages}",
                string.IsNullOrWhiteSpace(cmr.Remarks) ? "Sin observaciones." : cmr.Remarks,
            ],
            [
                new CommercialLineRow(
                    "Transporte por carretera (CMR)",
                    cmr.Packages.ToString(CultureInfo.InvariantCulture),
                    "—",
                    "—",
                    "—"),
            ],
            [$"Bultos: {cmr.Packages}"],
            [sealNote, "Documento de transporte; no es factura."],
            includePayment: false,
            brandDisplayName: await BrandNameAsync(cancellationToken),
            signatureBoxLabels: ["Firma remitente", "Firma transportista", "Firma destinatario"],
            signatureImageBoxIndex: 0);
        return CommercialPdf.Render(model, sealPng ?? await BrandLogoPngAsync(cancellationToken));
    }

    public async Task<HandlingUnitView> CreateHandlingUnitAsync(
        CreateHandlingUnitCommand command,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(command);
        var order = await _db.SalesOrders.SingleOrDefaultAsync(
            value => value.Id == command.SalesOrderId,
            cancellationToken)
            ?? throw new LogisticsException(
                LogisticsErrorKind.NotFound,
                "AAA-HU-0001",
                "El pedido de venta no existe.");
        _ = order;

        if (command.DeliveryId is Guid deliveryId)
        {
            var deliveryOk = await _db.Deliveries.AnyAsync(
                value =>
                    value.Id == deliveryId
                    && value.SalesOrderId == command.SalesOrderId,
                cancellationToken);
            if (!deliveryOk)
            {
                throw new LogisticsException(
                    LogisticsErrorKind.Validation,
                    "AAA-HU-0002",
                    "La entrega no pertenece al pedido.");
            }
        }

        var sscc = string.IsNullOrWhiteSpace(command.Sscc)
            ? Gs1Identity.NewSscc()
            : command.Sscc.Trim();
        var unit = new HandlingUnit(
            sscc,
            command.SalesOrderId,
            command.DeliveryId,
            command.PackageCount,
            _clock.UtcNow);
        unit.SetMeasures(
            command.LengthCm,
            command.WidthCm,
            command.HeightCm,
            command.GrossWeightKg);
        _db.HandlingUnits.Add(unit);
        try
        {
            await _db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            throw new LogisticsException(
                LogisticsErrorKind.Conflict,
                "AAA-HU-0003",
                "El SSCC ya existe.");
        }

        return ToHandlingUnit(unit);
    }

    public async Task<IReadOnlyCollection<HandlingUnitView>> ListHandlingUnitsByOrderAsync(
        Guid salesOrderId,
        CancellationToken cancellationToken = default)
    {
        var rows = await _db.HandlingUnits.AsNoTracking()
            .Where(value => value.SalesOrderId == salesOrderId)
            .OrderBy(value => value.CreatedUtc)
            .ToListAsync(cancellationToken);
        return rows.Select(ToHandlingUnit).ToArray();
    }

    public async Task<byte[]> RenderPackingListPdfAsync(
        Guid deliveryId,
        CancellationToken cancellationToken = default)
    {
        var delivery = await _db.Deliveries.AsNoTracking()
            .SingleOrDefaultAsync(value => value.Id == deliveryId, cancellationToken)
            ?? throw new LogisticsException(
                LogisticsErrorKind.NotFound,
                "AAA-HU-0004",
                "Entrega no encontrada.");
        var order = await _db.SalesOrders.AsNoTracking()
            .SingleAsync(value => value.Id == delivery.SalesOrderId, cancellationToken);
        var units = await _db.HandlingUnits.AsNoTracking()
            .Where(value =>
                value.DeliveryId == deliveryId
                || (value.DeliveryId == null
                    && value.SalesOrderId == delivery.SalesOrderId))
            .OrderBy(value => value.Sscc)
            .ToListAsync(cancellationToken);
        var lines = await _db.DeliveryLines.AsNoTracking()
            .Where(value => value.DeliveryId == deliveryId)
            .ToListAsync(cancellationToken);
        var issuer = await _db.IssuerFiscalProfiles.AsNoTracking()
            .OrderBy(value => value.LegalName)
            .FirstOrDefaultAsync(cancellationToken);
        var materialIds = lines.Select(line => line.MaterialId).Distinct().ToArray();
        var materials = await _db.Materials.AsNoTracking()
            .Where(value => materialIds.Contains(value.Id))
            .ToDictionaryAsync(value => value.Id, cancellationToken);

        var commercialLines = new List<CommercialLineRow>();
        if (units.Count == 0)
        {
            commercialLines.Add(new CommercialLineRow("(sin handling units)", "—", "—", "—", "—"));
        }
        else
        {
            commercialLines.AddRange(units.Select(unit =>
                new CommercialLineRow(
                    $"SSCC {unit.Sscc}",
                    unit.PackageCount.ToString(CultureInfo.InvariantCulture),
                    "bultos",
                    "—",
                    "—")));
        }

        foreach (var line in lines.Take(20))
        {
            var label = materials.TryGetValue(line.MaterialId, out var material)
                ? $"{material.Code} — {material.DisplayName}"
                : "Material (sin maestro)";
            commercialLines.Add(
                new CommercialLineRow(
                    label,
                    line.Quantity.ToString("0.####", CultureInfo.InvariantCulture),
                    line.UnitSnapshot,
                    "—",
                    "—"));
        }

        var customer = await _db.Customers.AsNoTracking()
            .SingleOrDefaultAsync(value => value.Id == delivery.CustomerId, cancellationToken);
        var customerLabel = customer is null
            ? "Cliente —"
            : $"{customer.Name}  NIF {customer.TaxId}";
        var model = CommercialPdf.Create(
            issuer,
            "PACKING LIST",
            delivery.Number,
            [
                $"Pedido: {order.Number}",
                $"Fecha: {delivery.DocumentDate:yyyy-MM-dd}",
                $"Incoterms: {order.Incoterms ?? "—"}",
                $"Aduana: {order.CustomsReference ?? "—"}",
            ],
            "Entrega",
            [delivery.DeliveryAddressSnapshot, customerLabel],
            commercialLines,
            [$"SSCC: {units.Count}", $"Líneas entrega: {lines.Count}"],
            ["Lista de empaque; no es factura."],
            includePayment: false,
            brandDisplayName: await BrandNameAsync(cancellationToken));
        return CommercialPdf.Render(model, await BrandLogoPngAsync(cancellationToken));
    }

}
