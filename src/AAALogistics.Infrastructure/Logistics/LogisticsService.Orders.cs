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

public sealed partial class LogisticsService
{
    public async Task<PurchaseOrderView> CreatePurchaseOrderAsync(
        CreatePurchaseOrderCommand command,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(command);
        if (command.Lines.Count == 0)
        {
            throw Validation(
                "AAA-PURCHASE-0002",
                "El pedido de compra debe contener líneas.");
        }

        await using var transaction =
            await _dbContext.Database.BeginTransactionAsync(cancellationToken);
        await _rlsSession.ApplyAsync(cancellationToken);

        var supplier = await _dbContext.Suppliers.SingleOrDefaultAsync(
            value => value.Id == command.SupplierId && value.IsActive,
            cancellationToken)
            ?? throw NotFound(
                "AAA-PURCHASE-0003",
                "El proveedor no existe o no está activo.");
        _ = supplier;

        await EnsureWarehouseOperationalAsync(
            command.DefaultWarehouseId,
            "AAA-PURCHASE-0004",
            cancellationToken);

        var materials = await LoadMaterialsAsync(
            command.Lines.Select(value => value.MaterialId),
            cancellationToken);
        var number = await TakeDocumentNumberAsync(
            "PURCHASE_ORDER",
            "PO",
            cancellationToken);
        var order = new PurchaseOrder(
            number,
            command.SupplierId,
            command.DocumentDate,
            command.ExpectedReceiptDate,
            command.DefaultWarehouseId,
            command.Currency,
            _clock.UtcNow,
            command.ExternalId);
        var lines = command.Lines.Select(line =>
        {
            var (material, unit) = GetMaterial(materials, line.MaterialId);
            EnsureQuantityScale(line.Quantity, unit);
            return new PurchaseOrderLine(
                order.Id,
                material.Id,
                line.Quantity,
                line.PurchasePrice,
                command.Currency,
                unit.Code);
        }).ToArray();

        _dbContext.PurchaseOrders.Add(order);
        _dbContext.PurchaseOrderLines.AddRange(lines);
        await _dbContext.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return ToView(order, lines);
    }

    public async Task<SalesOrderView> CreateSalesOrderAsync(
        CreateSalesOrderCommand command,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(command);
        if (command.Lines.Count == 0)
        {
            throw Validation(
                "AAA-SALES-0002",
                "El pedido de venta debe contener líneas.");
        }

        await using var transaction =
            await _dbContext.Database.BeginTransactionAsync(cancellationToken);
        await _rlsSession.ApplyAsync(cancellationToken);
        var customer = await _dbContext.Customers.SingleOrDefaultAsync(
            value => value.Id == command.CustomerId && value.IsActive,
            cancellationToken)
            ?? throw NotFound(
                "AAA-SALES-0003",
                "El cliente no existe o no está activo.");
        await EnsureWarehouseOperationalAsync(
            command.DefaultWarehouseId,
            "AAA-SALES-0004",
            cancellationToken);

        var materials = await LoadMaterialsAsync(
            command.Lines.Select(value => value.MaterialId),
            cancellationToken);
        var number = await TakeDocumentNumberAsync(
            "SALES_ORDER",
            "SO",
            cancellationToken);
        var order = new SalesOrder(
            number,
            customer.Id,
            command.DefaultWarehouseId,
            command.RequestedDeliveryDate,
            command.Currency,
            customer.AddressLine1,
            customer.AddressLine2,
            customer.City,
            customer.Region,
            customer.PostalCode,
            customer.CountryCode,
            _clock.UtcNow,
            command.ExternalId);
        order.SetTradeTerms(command.Incoterms, command.CustomsReference);
        var lines = command.Lines.Select(line =>
        {
            var (material, unit) = GetMaterial(materials, line.MaterialId);
            EnsureQuantityScale(line.Quantity, unit);
            return new SalesOrderLine(
                order.Id,
                material.Id,
                line.Quantity,
                material.CatalogPrice,
                command.Currency,
                unit.Code);
        }).ToArray();

        _dbContext.SalesOrders.Add(order);
        _dbContext.SalesOrderLines.AddRange(lines);
        await _dbContext.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return ToView(order, lines);
    }

    public async Task<SalesOrderView> UpdateSalesOrderTradeTermsAsync(
        UpdateSalesOrderTradeTermsCommand command,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(command);
        await using var transaction =
            await _dbContext.Database.BeginTransactionAsync(cancellationToken);
        await _rlsSession.ApplyAsync(cancellationToken);
        var order = await _dbContext.SalesOrders.SingleOrDefaultAsync(
            value => value.Id == command.SalesOrderId,
            cancellationToken)
            ?? throw NotFound(
                "AAA-SALES-0005",
                "El pedido de venta no existe.");
        if (order.Status is SalesOrderStatus.Cancelled
            or SalesOrderStatus.Closed
            or SalesOrderStatus.Rejected)
        {
            throw Validation(
                "AAA-SALES-0006",
                "El pedido no admite actualización de Incoterms.");
        }

        order.SetTradeTerms(command.Incoterms, command.CustomsReference);
        var lines = await _dbContext.SalesOrderLines
            .Where(value => value.SalesOrderId == order.Id)
            .ToListAsync(cancellationToken);
        await _dbContext.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return ToView(order, lines);
    }

    public async Task<IReadOnlyCollection<PurchaseOrderView>> ListPurchaseOrdersAsync(
        CancellationToken cancellationToken = default)
    {
        await using var transaction =
            await _dbContext.Database.BeginTransactionAsync(cancellationToken);
        await _rlsSession.ApplyAsync(cancellationToken);
        var orders = await _dbContext.PurchaseOrders
            .AsNoTracking()
            .OrderByDescending(value => value.CreatedUtc)
            .Take(200)
            .ToListAsync(cancellationToken);
        if (orders.Count == 0)
        {
            await transaction.CommitAsync(cancellationToken);
            return [];
        }

        var ids = orders.Select(value => value.Id).ToArray();
        var lines = await _dbContext.PurchaseOrderLines
            .AsNoTracking()
            .Where(value => ids.Contains(value.PurchaseOrderId))
            .ToListAsync(cancellationToken);
        var linesByOrder = lines
            .GroupBy(value => value.PurchaseOrderId)
            .ToDictionary(
                group => group.Key,
                group => (IEnumerable<PurchaseOrderLine>)group.ToArray());
        var result = orders
            .Select(order => ToView(
                order,
                linesByOrder.TryGetValue(order.Id, out var orderLines)
                    ? orderLines
                    : []))
            .ToArray();
        await transaction.CommitAsync(cancellationToken);
        return result;
    }

    public async Task<PurchaseOrderView> GetPurchaseOrderAsync(
        Guid purchaseOrderId,
        CancellationToken cancellationToken = default)
    {
        await using var transaction =
            await _dbContext.Database.BeginTransactionAsync(cancellationToken);
        await _rlsSession.ApplyAsync(cancellationToken);
        var order = await _dbContext.PurchaseOrders
            .AsNoTracking()
            .SingleOrDefaultAsync(value => value.Id == purchaseOrderId, cancellationToken)
            ?? throw NotFound(
                "AAA-PURCHASE-0005",
                "El pedido de compra no existe.");
        var lines = await _dbContext.PurchaseOrderLines
            .AsNoTracking()
            .Where(value => value.PurchaseOrderId == purchaseOrderId)
            .ToListAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return ToView(order, lines);
    }

    public async Task<IReadOnlyCollection<SalesOrderView>> ListSalesOrdersAsync(
        CancellationToken cancellationToken = default,
        Guid? customerId = null)
    {
        await using var transaction =
            await _dbContext.Database.BeginTransactionAsync(cancellationToken);
        await _rlsSession.ApplyAsync(cancellationToken);
        var query = _dbContext.SalesOrders.AsNoTracking().AsQueryable();
        if (customerId is not null)
        {
            query = query.Where(value => value.CustomerId == customerId.Value);
        }

        var orders = await query
            .OrderByDescending(value => value.CreatedUtc)
            .Take(200)
            .ToListAsync(cancellationToken);
        if (orders.Count == 0)
        {
            await transaction.CommitAsync(cancellationToken);
            return [];
        }

        var ids = orders.Select(value => value.Id).ToArray();
        var lines = await _dbContext.SalesOrderLines
            .AsNoTracking()
            .Where(value => ids.Contains(value.SalesOrderId))
            .ToListAsync(cancellationToken);
        var linesByOrder = lines
            .GroupBy(value => value.SalesOrderId)
            .ToDictionary(
                group => group.Key,
                group => (IEnumerable<SalesOrderLine>)group.ToArray());
        var result = orders
            .Select(order => ToView(
                order,
                linesByOrder.TryGetValue(order.Id, out var orderLines)
                    ? orderLines
                    : []))
            .ToArray();
        await transaction.CommitAsync(cancellationToken);
        return result;
    }

    public async Task<IReadOnlyCollection<DeliverySummaryView>> ListDeliveriesAsync(
        Guid? salesOrderId = null,
        CancellationToken cancellationToken = default)
    {
        await using var transaction =
            await _dbContext.Database.BeginTransactionAsync(cancellationToken);
        await _rlsSession.ApplyAsync(cancellationToken);
        var query = _dbContext.Deliveries.AsNoTracking().AsQueryable();
        if (salesOrderId is Guid orderId)
        {
            query = query.Where(value => value.SalesOrderId == orderId);
        }

        var deliveries = await query
            .OrderByDescending(value => value.PostedUtc)
            .Take(200)
            .ToListAsync(cancellationToken);
        var orderIds = deliveries.Select(value => value.SalesOrderId).Distinct().ToArray();
        var orderNumbers = orderIds.Length == 0
            ? new Dictionary<Guid, string>()
            : await _dbContext.SalesOrders.AsNoTracking()
                .Where(value => orderIds.Contains(value.Id))
                .ToDictionaryAsync(value => value.Id, value => value.Number, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return deliveries.Select(delivery => new DeliverySummaryView(
            delivery.Id,
            delivery.Number,
            delivery.SalesOrderId,
            orderNumbers.TryGetValue(delivery.SalesOrderId, out var number) ? number : null,
            delivery.DocumentDate,
            delivery.CustomerId)).ToArray();
    }

    public async Task<IReadOnlyCollection<GoodsReceiptSummaryView>> ListGoodsReceiptsAsync(
        Guid? purchaseOrderId = null,
        CancellationToken cancellationToken = default)
    {
        await using var transaction =
            await _dbContext.Database.BeginTransactionAsync(cancellationToken);
        await _rlsSession.ApplyAsync(cancellationToken);
        var query = _dbContext.GoodsReceipts.AsNoTracking().AsQueryable();
        if (purchaseOrderId is Guid poId)
        {
            query = query.Where(value => value.PurchaseOrderId == poId);
        }

        var receipts = await query
            .OrderByDescending(value => value.PostedUtc)
            .Take(200)
            .ToListAsync(cancellationToken);
        var poIds = receipts.Select(value => value.PurchaseOrderId).Distinct().ToArray();
        var poNumbers = poIds.Length == 0
            ? new Dictionary<Guid, string>()
            : await _dbContext.PurchaseOrders.AsNoTracking()
                .Where(value => poIds.Contains(value.Id))
                .ToDictionaryAsync(value => value.Id, value => value.Number, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return receipts.Select(receipt => new GoodsReceiptSummaryView(
            receipt.Id,
            receipt.Number,
            receipt.PurchaseOrderId,
            poNumbers.TryGetValue(receipt.PurchaseOrderId, out var number) ? number : null,
            receipt.DocumentDate,
            receipt.SupplierId)).ToArray();
    }

    public async Task<IReadOnlyCollection<DocumentNumberRangeView>> ListDocumentNumberRangesAsync(
        CancellationToken cancellationToken = default)
    {
        await using var transaction =
            await _dbContext.Database.BeginTransactionAsync(cancellationToken);
        await _rlsSession.ApplyAsync(cancellationToken);
        var rows = await _dbContext.DocumentNumberRanges.AsNoTracking()
            .OrderBy(value => value.DocumentType)
            .ToListAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return rows.Select(row => new DocumentNumberRangeView(
            row.DocumentType,
            row.Prefix,
            row.NextValue)).ToArray();
    }

    public async Task<DocumentNumberRangeView> UpsertDocumentNumberRangeAsync(
        string documentType,
        string prefix,
        long nextValue,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(documentType) || string.IsNullOrWhiteSpace(prefix))
        {
            throw new LogisticsException(
                LogisticsErrorKind.Validation,
                "AAA-NUM-0001",
                "Tipo de documento y prefijo son obligatorios.");
        }

        if (nextValue < 1)
        {
            throw new LogisticsException(
                LogisticsErrorKind.Validation,
                "AAA-NUM-0002",
                "El próximo número debe ser ≥ 1.");
        }

        await using var transaction =
            await _dbContext.Database.BeginTransactionAsync(cancellationToken);
        await _rlsSession.ApplyAsync(cancellationToken);
        var type = documentType.Trim();
        var range = await _dbContext.DocumentNumberRanges
            .SingleOrDefaultAsync(value => value.DocumentType == type, cancellationToken);
        if (range is null)
        {
            range = new DocumentNumberRange(type, prefix.Trim());
            _dbContext.DocumentNumberRanges.Add(range);
        }

        try
        {
            range.Reconfigure(prefix.Trim(), nextValue);
        }
        catch (InvalidOperationException exception)
        {
            throw new LogisticsException(
                LogisticsErrorKind.Validation,
                "AAA-NUM-0003",
                exception.Message);
        }

        await _dbContext.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return new DocumentNumberRangeView(range.DocumentType, range.Prefix, range.NextValue);
    }

    public async Task<ConfirmSalesOrderResult> ConfirmSalesOrderAsync(
        Guid salesOrderId,
        CancellationToken cancellationToken = default)
    {

        await using var transaction =
            await _dbContext.Database.BeginTransactionAsync(cancellationToken);
        await _rlsSession.ApplyAsync(cancellationToken);
        var order = await _dbContext.SalesOrders.SingleOrDefaultAsync(
            value => value.Id == salesOrderId,
            cancellationToken)
            ?? throw NotFound(
                "AAA-SALES-0005",
                "El pedido de venta no existe.");
        var lines = await _dbContext.SalesOrderLines
            .Where(value => value.SalesOrderId == salesOrderId)
            .ToListAsync(cancellationToken);

        var materialIds = lines.Select(value => value.MaterialId).Distinct().ToArray();
        var materialsForCredit = await _dbContext.Materials.AsNoTracking()
            .Where(value => materialIds.Contains(value.Id))
            .ToDictionaryAsync(value => value.Id, cancellationToken);
        var estimatedAmount = lines.Sum(line =>
        {
            materialsForCredit.TryGetValue(line.MaterialId, out var material);
            var price = material?.CatalogPrice ?? 0m;
            return price * line.RequestedQuantity;
        });
        await _industrial.EnsureCreditAllowsConfirmAsync(
            order.CustomerId,
            _requestContext.CompanyId,
            estimatedAmount,
            cancellationToken);

        // Global ATP advisory per material+warehouse before grain snapshot,
        // so concurrent GR/putaway cannot inflate unlocked locations.
        foreach (var materialId in materialIds.OrderBy(value => value))
        {
            var atpLockKey = string.Create(
                CultureInfo.InvariantCulture,
                $"atp:{materialId:N}:{order.DefaultWarehouseId:N}");
            await _dbContext.Database.ExecuteSqlInterpolatedAsync(
                $"SELECT pg_advisory_xact_lock(hashtextextended({atpLockKey}, 0))",
                cancellationToken);
        }

        // House stock only (OwnerCustomerId == Empty) for standard ATP confirm.
        var availableGrains = await _dbContext.StockBalances
            .Where(value =>
                materialIds.Contains(value.MaterialId)
                && value.WarehouseId == order.DefaultWarehouseId
                && value.Status == StockStatus.Available
                && value.OwnerCustomerId == Guid.Empty)
            .Select(value => new
            {
                value.MaterialId,
                value.WarehouseId,
                value.LocationId,
                value.LotId,
            })
            .ToListAsync(cancellationToken);
        await LockStockAsync(
            availableGrains.Select(value =>
                (value.MaterialId, value.WarehouseId, value.LocationId, value.LotId)),
            cancellationToken);

        var onHandByMaterial = await _dbContext.StockBalances
            .Where(value =>
                materialIds.Contains(value.MaterialId)
                && value.WarehouseId == order.DefaultWarehouseId
                && value.Status == StockStatus.Available
                && value.OwnerCustomerId == Guid.Empty)
            .GroupBy(value => value.MaterialId)
            .Select(group => new
            {
                MaterialId = group.Key,
                Quantity = group.Sum(value => value.Quantity),
            })
            .ToDictionaryAsync(
                value => value.MaterialId,
                value => value.Quantity,
                cancellationToken);

        var reservedByOthers = await _dbContext.StockReservations
            .Where(value =>
                value.IsActive
                && value.WarehouseId == order.DefaultWarehouseId
                && materialIds.Contains(value.MaterialId)
                && value.SalesOrderId != order.Id)
            .GroupBy(value => value.MaterialId)
            .Select(group => new
            {
                MaterialId = group.Key,
                Quantity = group.Sum(
                    value => value.Quantity - value.ConsumedQuantity),
            })
            .ToDictionaryAsync(
                value => value.MaterialId,
                value => value.Quantity,
                cancellationToken);

        var remainingAtp = new Dictionary<Guid, decimal>();
        foreach (var materialId in materialIds)
        {
            onHandByMaterial.TryGetValue(materialId, out var onHand);
            reservedByOthers.TryGetValue(materialId, out var reserved);
            remainingAtp[materialId] = Math.Max(0m, onHand - reserved);
        }

        var warnings = new List<string>();
        var now = _clock.UtcNow;
        foreach (var line in lines)
        {
            var openQty = line.RequestedQuantity;
            remainingAtp.TryGetValue(line.MaterialId, out var atp);
            var reserveQty = Math.Min(openQty, atp);
            if (reserveQty > 0)
            {
                _dbContext.StockReservations.Add(
                    new StockReservation(
                        order.Id,
                        line.Id,
                        line.MaterialId,
                        order.DefaultWarehouseId,
                        reserveQty,
                        now));
                remainingAtp[line.MaterialId] = atp - reserveQty;
            }

            if (reserveQty < openQty)
            {
                var uncovered = openQty - reserveQty;
                warnings.Add(
                    string.Create(
                        CultureInfo.InvariantCulture,
                        $"Material {line.MaterialId:D}: sin cubrir {uncovered}."));
            }
        }

        order.Confirm(lines, now);
        await _dbContext.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return new ConfirmSalesOrderResult(
            order.Id,
            order.Status.ToString(),
            warnings);
    }
}

