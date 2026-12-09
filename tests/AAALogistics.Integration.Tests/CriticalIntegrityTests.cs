using System.Globalization;
using System.IO.Compression;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using AAALogistics.Application.Authentication;
using AAALogistics.Application.Exports;
using AAALogistics.Application.Logistics;
using AAALogistics.Contracts;
using AAALogistics.Domain.Inventory;
using AAALogistics.Domain.Sales;
using AAALogistics.Domain.Security;
using AAALogistics.Domain.Studio;
using AAALogistics.Domain.Warehouse;
using AAALogistics.Infrastructure.Persistence;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace AAALogistics.Integration.Tests;

public sealed class CriticalIntegrityTests : IAsyncLifetime
{
    private readonly LogisticsApiFactory _factory = new();
    private bool _started;
    private bool _databaseAvailable;

    public async Task InitializeAsync()
    {
        try
        {
            await _factory.PrepareDatabaseAsync();
            _ = _factory.CreateClient();
            _started = true;
            _databaseAvailable = true;
        }
        catch (Exception exception) when (
            exception is NpgsqlException
            || exception is TimeoutException
            || exception.GetBaseException() is NpgsqlException)
        {
            _databaseAvailable = DatabaseAvailability.RequireOrUnavailable(exception);
        }
    }

    public async Task DisposeAsync()
    {
        if (_started)
        {
            UseCaller(null);
            await _factory.DisposeAsync();
        }

        if (_databaseAvailable)
        {
            await _factory.CleanupAsync();
        }
    }

    [SkippableFact]
    public async Task Plant_User_Creates_Warehouse_And_Cannot_Putaway_In_Another_Plant()
    {
        DatabaseAvailability.SkipIfUnavailable(_databaseAvailable);
        UseCaller(null);

        await using var scope = _factory.Services.CreateAsyncScope();
        var service = scope.ServiceProvider.GetRequiredService<ILogisticsService>();
        var extended = scope.ServiceProvider.GetRequiredService<IExtendedLogisticsService>();
        var industrial = scope.ServiceProvider.GetRequiredService<IIndustrialLogisticsService>();
        var studio = scope.ServiceProvider.GetRequiredService<IStudioService>();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();

        var suffix = Guid.CreateVersion7().ToString("N")[..6].ToUpperInvariant();
        var company = await industrial.CreateCompanyAsync(
            new CreateCompanyCommand($"CO{suffix}", $"Sociedad {suffix}", $"T{suffix}", "EUR"));
        var plant = await studio.CreatePlantAsync(
            new CreatePlantCommand(company.Id, $"P1{suffix}", "Planta 1"));
        var otherPlant = await studio.CreatePlantAsync(
            new CreatePlantCommand(company.Id, $"P2{suffix}", "Planta 2"));

        var orphanUser = Guid.CreateVersion7();
        UseCaller(orphanUser, roles: AppRoles.Almacen);
        var orphan = await Assert.ThrowsAsync<LogisticsException>(() =>
            service.CreateWarehouseAsync(
                new CreateWarehouseCommand($"OR{suffix}", "Huérfano")));
        Assert.Equal("AAA-SCOPE-0001", orphan.Code);
        Assert.Equal(LogisticsErrorKind.Forbidden, orphan.Kind);
        Assert.False(await db.Warehouses.AnyAsync(value => value.Code == $"OR{suffix}"));

        var admin = Guid.CreateVersion7();
        UseCaller(admin, roles: AppRoles.Admin);
        var unscoped = await service.CreateWarehouseAsync(
            new CreateWarehouseCommand($"UA{suffix}", "Admin sin planta"));
        Assert.False(await db.PlantWarehouses.AnyAsync(
            value => value.WarehouseId == unscoped.Id));

        db.UserOrgContexts.Add(new UserOrgContext(admin, company.Id, plant.Id));
        await db.SaveChangesAsync();
        var enrolledByAdmin = await service.CreateWarehouseAsync(
            new CreateWarehouseCommand($"EA{suffix}", "Admin con planta"));
        Assert.True(await db.PlantWarehouses.AnyAsync(value =>
            value.WarehouseId == enrolledByAdmin.Id && value.PlantId == plant.Id));

        var plantUser = Guid.CreateVersion7();
        db.UserOrgContexts.Add(new UserOrgContext(plantUser, company.Id, plant.Id));
        await db.SaveChangesAsync();
        UseCaller(plantUser, roles: AppRoles.Almacen);

        var own = await service.CreateWarehouseAsync(
            new CreateWarehouseCommand($"OW{suffix}", "Almacén de planta"));
        Assert.True(await db.PlantWarehouses.AnyAsync(value =>
            value.WarehouseId == own.Id && value.PlantId == plant.Id));
        var listed = await service.ListWarehousesAsync();
        Assert.Contains(listed, value => value.Id == own.Id);

        var unit = await service.CreateUnitOfMeasureAsync(
            new CreateUnitOfMeasureCommand($"U{suffix}", "Unidad", 0));
        var material = await service.CreateMaterialAsync(
            new CreateMaterialCommand(
                $"M{suffix}",
                "Material planta",
                unit.Id,
                1m,
                "EUR",
                null));
        await service.PostAdjustmentAsync(
            new PostAdjustmentCommand(
                $"adj-{suffix}",
                material.Id,
                own.Id,
                4m,
                StockMovementType.Adjustment,
                "Alta"));
        var zone = await extended.CreateLocationAsync(
            new CreateLocationNodeCommand(
                own.Id,
                "Z1",
                "Zona 1",
                LocationNodeKind.Zone,
                null));
        var putaway = await service.PostPutawayAsync(
            new PostPutawayCommand(
                $"put-{suffix}",
                material.Id,
                own.Id,
                zone.Id,
                1m));
        Assert.NotEmpty(putaway.MovementIds);

        UseCaller(null);
        var foreign = await service.CreateWarehouseAsync(
            new CreateWarehouseCommand($"FR{suffix}", "Otra planta"));
        db.PlantWarehouses.Add(new PlantWarehouse(otherPlant.Id, foreign.Id));
        await db.SaveChangesAsync();

        UseCaller(plantUser, roles: AppRoles.Almacen);
        var after = await service.ListWarehousesAsync();
        Assert.Contains(after, value => value.Id == own.Id);
        Assert.DoesNotContain(after, value => value.Id == foreign.Id);

        var denied = await Assert.ThrowsAsync<LogisticsException>(() =>
            service.PostPutawayAsync(
                new PostPutawayCommand(
                    $"put-deny-{suffix}",
                    material.Id,
                    foreign.Id,
                    zone.Id,
                    1m)));
        Assert.Equal("AAA-SCOPE-0001", denied.Code);
        Assert.Equal(LogisticsErrorKind.Forbidden, denied.Kind);
    }

    [SkippableFact]
    public async Task Inventory_Count_Post_Rejects_Same_Actor_Stale_Snapshot_And_Double_Post()
    {
        DatabaseAvailability.SkipIfUnavailable(_databaseAvailable);
        UseCaller(null);

        var suffix = Guid.CreateVersion7().ToString("N")[..6].ToUpperInvariant();
        Guid warehouseId;
        Guid materialA;
        Guid materialB;
        Guid countId;
        string countNumber;
        var creator = Guid.CreateVersion7();
        var poster = Guid.CreateVersion7();

        await using (var scope = _factory.Services.CreateAsyncScope())
        {
            var service = scope.ServiceProvider.GetRequiredService<ILogisticsService>();
            var unit = await service.CreateUnitOfMeasureAsync(
                new CreateUnitOfMeasureCommand($"C{suffix}", "Unidad recuento", 0));
            var warehouse = await service.CreateWarehouseAsync(
                new CreateWarehouseCommand($"CW{suffix}", "Almacén recuento"));
            warehouseId = warehouse.Id;
            materialA = (await service.CreateMaterialAsync(
                new CreateMaterialCommand($"CA{suffix}", "Mat A", unit.Id, 1m, "EUR", null))).Id;
            materialB = (await service.CreateMaterialAsync(
                new CreateMaterialCommand($"CB{suffix}", "Mat B", unit.Id, 1m, "EUR", null))).Id;
        }

        await using (var scope = _factory.Services.CreateAsyncScope())
        {
            UseCaller(creator, roles: AppRoles.Admin);
            var service = scope.ServiceProvider.GetRequiredService<ILogisticsService>();
            var count = await service.CreateInventoryCountAsync(
                new CreateInventoryCountCommand(
                    warehouseId,
                    [
                        new CreateInventoryCountLineCommand(materialA, 5m),
                        new CreateInventoryCountLineCommand(materialB, 2m),
                    ]));
            countId = count.Id;
            countNumber = count.Number;
            Assert.All(count.Lines, line => Assert.Equal(0m, line.SystemQuantity));
        }

        await using (var scope = _factory.Services.CreateAsyncScope())
        {
            UseCaller(creator, roles: AppRoles.Admin);
            var service = scope.ServiceProvider.GetRequiredService<ILogisticsService>();
            var sameActor = await Assert.ThrowsAsync<LogisticsException>(() =>
                service.PostInventoryCountAsync($"count-sod-{suffix}", countId));
            Assert.Equal("AAA-COUNT-0007", sameActor.Code);
            Assert.Equal(LogisticsErrorKind.Conflict, sameActor.Kind);
        }

        PostingResult posted;
        await using (var scope = _factory.Services.CreateAsyncScope())
        {
            UseCaller(poster, roles: AppRoles.Admin);
            var service = scope.ServiceProvider.GetRequiredService<ILogisticsService>();
            posted = await service.PostInventoryCountAsync($"count-ok-{suffix}", countId);
        }

        Assert.Equal(2, posted.MovementIds.Count);
        await using (var scope = _factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var movements = await db.StockMovements.AsNoTracking()
                .Where(value => value.OriginDocumentId == countId)
                .ToListAsync();
            Assert.Equal(2, movements.Count);
            var correlation = Assert.Single(
                movements.Select(value => value.CorrelatedOperationId).Distinct());
            Assert.NotNull(correlation);
            Assert.All(movements, value => Assert.Equal($"RECUENTO {countNumber}", value.Reason));
        }

        await using (var scope = _factory.Services.CreateAsyncScope())
        {
            UseCaller(poster, roles: AppRoles.Admin);
            var service = scope.ServiceProvider.GetRequiredService<ILogisticsService>();
            var second = await Assert.ThrowsAsync<LogisticsException>(() =>
                service.PostInventoryCountAsync($"count-again-{suffix}", countId));
            Assert.Equal("AAA-COUNT-0004", second.Code);
        }

        Guid staleId;
        await using (var scope = _factory.Services.CreateAsyncScope())
        {
            UseCaller(creator, roles: AppRoles.Admin);
            var service = scope.ServiceProvider.GetRequiredService<ILogisticsService>();
            var stale = await service.CreateInventoryCountAsync(
                new CreateInventoryCountCommand(
                    warehouseId,
                    [new CreateInventoryCountLineCommand(materialA, 9m)]));
            staleId = stale.Id;
            Assert.Equal(5m, Assert.Single(stale.Lines).SystemQuantity);
        }

        await using (var scope = _factory.Services.CreateAsyncScope())
        {
            UseCaller(null);
            var service = scope.ServiceProvider.GetRequiredService<ILogisticsService>();
            await service.PostAdjustmentAsync(
                new PostAdjustmentCommand(
                    $"adj-stale-{suffix}",
                    materialA,
                    warehouseId,
                    3m,
                    StockMovementType.Adjustment,
                    "Movimiento posterior"));
        }

        await using (var scope = _factory.Services.CreateAsyncScope())
        {
            UseCaller(poster, roles: AppRoles.Admin);
            var service = scope.ServiceProvider.GetRequiredService<ILogisticsService>();
            // Recompute under lock: Counted 9 − live 8 = +1 (no AAA-COUNT-0006 reject).
            var stalePost = await service.PostInventoryCountAsync($"count-stale-{suffix}", staleId);
            Assert.Single(stalePost.MovementIds);
        }

        await using (var scope = _factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var status = await db.InventoryCounts.AsNoTracking()
                .Where(value => value.Id == staleId)
                .Select(value => value.Status)
                .SingleAsync();
            Assert.Equal(InventoryCountStatus.Posted, status);
            var onHand = await db.StockBalances.AsNoTracking()
                .Where(value =>
                    value.MaterialId == materialA
                    && value.WarehouseId == warehouseId
                    && value.LotId == Guid.Empty
                    && value.OwnerCustomerId == Guid.Empty)
                .SumAsync(value => value.Quantity);
            Assert.Equal(9m, onHand);
        }
    }

    [SkippableFact]
    public async Task Concurrent_Count_Posts_With_Different_Keys_Apply_Once()
    {
        DatabaseAvailability.SkipIfUnavailable(_databaseAvailable);
        UseCaller(null);

        var suffix = Guid.CreateVersion7().ToString("N")[..6].ToUpperInvariant();
        Guid warehouseId;
        Guid materialId;
        Guid countId;
        var creator = Guid.CreateVersion7();
        var poster = Guid.CreateVersion7();

        await using (var scope = _factory.Services.CreateAsyncScope())
        {
            var service = scope.ServiceProvider.GetRequiredService<ILogisticsService>();
            var unit = await service.CreateUnitOfMeasureAsync(
                new CreateUnitOfMeasureCommand($"K{suffix}", "Unidad carrera", 0));
            warehouseId = (await service.CreateWarehouseAsync(
                new CreateWarehouseCommand($"KW{suffix}", "Almacén carrera"))).Id;
            materialId = (await service.CreateMaterialAsync(
                new CreateMaterialCommand($"KM{suffix}", "Mat carrera", unit.Id, 1m, "EUR", null))).Id;
        }

        await using (var scope = _factory.Services.CreateAsyncScope())
        {
            UseCaller(creator, roles: AppRoles.Admin);
            var service = scope.ServiceProvider.GetRequiredService<ILogisticsService>();
            countId = (await service.CreateInventoryCountAsync(
                new CreateInventoryCountCommand(
                    warehouseId,
                    [new CreateInventoryCountLineCommand(materialId, 2m)]))).Id;
        }

        UseCaller(poster, roles: AppRoles.Admin);
        var first = PostCountAsync($"race-a-{suffix}", countId);
        var second = PostCountAsync($"race-b-{suffix}", countId);
        var completed = await Task.WhenAll(
            ObserveAsync(first),
            ObserveAsync(second));
        var successes = completed.Count(value => value.Error is null);
        var failure = completed.Single(value => value.Error is not null).Error;
        Assert.Equal(1, successes);
        var conflict = Assert.IsType<LogisticsException>(failure);
        Assert.Equal("AAA-COUNT-0004", conflict.Code);

        await using var check = _factory.Services.CreateAsyncScope();
        var db = check.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var quantity = await db.StockBalances.AsNoTracking()
            .Where(value =>
                value.MaterialId == materialId
                && value.WarehouseId == warehouseId
                && value.LotId == Guid.Empty
                && value.OwnerCustomerId == Guid.Empty)
            .SumAsync(value => value.Quantity);
        Assert.Equal(2m, quantity);
        var status = await db.InventoryCounts.AsNoTracking()
            .Where(value => value.Id == countId)
            .Select(value => value.Status)
            .SingleAsync();
        Assert.Equal(InventoryCountStatus.Posted, status);
    }

    [SkippableFact]
    public async Task Portal_Sales_Order_Rejects_Warehouse_Other_Than_Fulfillment()
    {
        DatabaseAvailability.SkipIfUnavailable(_databaseAvailable);
        UseCaller(null);

        await using var scope = _factory.Services.CreateAsyncScope();
        var service = scope.ServiceProvider.GetRequiredService<ILogisticsService>();
        var suffix = Guid.CreateVersion7().ToString("N")[..6].ToUpperInvariant();
        var unit = await service.CreateUnitOfMeasureAsync(
            new CreateUnitOfMeasureCommand($"V{suffix}", "Unidad portal", 0));
        var fulfillment = await service.CreateWarehouseAsync(
            new CreateWarehouseCommand(_factory.FulfillmentCode, "Expedición portal"));
        var other = await service.CreateWarehouseAsync(
            new CreateWarehouseCommand($"OT{suffix}", "Otro almacén"));
        Assert.Equal(_factory.FulfillmentCode, fulfillment.Code);
        var material = await service.CreateMaterialAsync(
            new CreateMaterialCommand($"VM{suffix}", "Material portal", unit.Id, 2m, "EUR", null));
        var customer = await service.CreateCustomerAsync(
            new CreatePartyCommand(
                $"Cliente {suffix}",
                $"TX{suffix}",
                "Calle 1",
                null,
                "Madrid",
                null,
                "28001",
                "ES",
                null));

        var portalUser = Guid.CreateVersion7();
        UseCaller(portalUser, customer.Id, AppRoles.Customer);
        var visible = await service.ListWarehousesForPortalAsync();
        var only = Assert.Single(visible);
        Assert.Equal(fulfillment.Id, only.Id);

        var rejected = await Assert.ThrowsAsync<LogisticsException>(() =>
            service.CreateSalesOrderAsync(
                new CreateSalesOrderCommand(
                    customer.Id,
                    other.Id,
                    DateOnly.FromDateTime(DateTime.UtcNow.AddDays(3)),
                    "EUR",
                    null,
                    [new CreateSalesOrderLineCommand(material.Id, 1m)])));
        Assert.Equal("AAA-PORTAL-0022", rejected.Code);
        Assert.Equal(LogisticsErrorKind.Forbidden, rejected.Kind);

        var created = await service.CreateSalesOrderAsync(
            new CreateSalesOrderCommand(
                customer.Id,
                fulfillment.Id,
                DateOnly.FromDateTime(DateTime.UtcNow.AddDays(3)),
                "EUR",
                null,
                [new CreateSalesOrderLineCommand(material.Id, 1m)]));
        Assert.False(string.IsNullOrWhiteSpace(created.Number));
        Assert.Equal(customer.Id, created.CustomerId);
    }

    [SkippableFact]
    public async Task Opening_Import_Posts_Once_And_Rejects_A_Second_Opening()
    {
        DatabaseAvailability.SkipIfUnavailable(_databaseAvailable);
        UseCaller(null);

        var suffix = Guid.CreateVersion7().ToString("N")[..6].ToUpperInvariant();
        Guid materialId;
        Guid warehouseId;
        string materialCode;
        string warehouseCode;
        await using (var scope = _factory.Services.CreateAsyncScope())
        {
            var service = scope.ServiceProvider.GetRequiredService<ILogisticsService>();
            var unit = await service.CreateUnitOfMeasureAsync(
                new CreateUnitOfMeasureCommand($"IO{suffix}", "Unidad apertura", 0));
            var warehouse = await service.CreateWarehouseAsync(
                new CreateWarehouseCommand($"IW{suffix}", "Almacén apertura"));
            var material = await service.CreateMaterialAsync(
                new CreateMaterialCommand($"IM{suffix}", "Material apertura", unit.Id, 1m, "EUR", null));
            materialId = material.Id;
            warehouseId = warehouse.Id;
            materialCode = material.Code;
            warehouseCode = warehouse.Code;
        }

        await using var workbook = OpeningWorkbook(materialCode, warehouseCode, 7m);
        await using (var scope = _factory.Services.CreateAsyncScope())
        {
            var imports = scope.ServiceProvider.GetRequiredService<IExcelImportService>();
            workbook.Position = 0;
            var preview = await imports.PreviewStockOpeningAsync(workbook);
            Assert.Equal(1, preview.ValidRows);

            workbook.Position = 0;
            var first = await imports.CommitStockOpeningAsync(workbook, $"opening-{suffix}");
            Assert.Equal(1, first.CreatedOrUpdated);
            Assert.Empty(first.Messages);

            workbook.Position = 0;
            var second = await imports.CommitStockOpeningAsync(workbook, $"opening-again-{suffix}");
            Assert.Equal(0, second.CreatedOrUpdated);
            Assert.Contains(second.Messages, message => message.Contains("abrir stock", StringComparison.OrdinalIgnoreCase));
        }

        await using (var scope = _factory.Services.CreateAsyncScope())
        {
            var service = scope.ServiceProvider.GetRequiredService<ILogisticsService>();
            var stock = await service.GetStockAsync();
            var onHand = stock
                .Where(value => value.MaterialId == materialId && value.WarehouseId == warehouseId)
                .Sum(value => value.Quantity);
            Assert.Equal(7m, onHand);
        }
    }

    [SkippableFact]
    public async Task Goods_Receipt_Requires_Approved_Purchase_Order()
    {
        DatabaseAvailability.SkipIfUnavailable(_databaseAvailable);
        UseCaller(null);

        var suffix = Guid.CreateVersion7().ToString("N")[..6].ToUpperInvariant();
        var buyer = Guid.CreateVersion7();
        var approver = Guid.CreateVersion7();
        Guid warehouseId;
        Guid lineId;
        Guid orderId;

        await using (var scope = _factory.Services.CreateAsyncScope())
        {
            var service = scope.ServiceProvider.GetRequiredService<ILogisticsService>();
            var studio = scope.ServiceProvider.GetRequiredService<IStudioService>();
            var unit = await service.CreateUnitOfMeasureAsync(
                new CreateUnitOfMeasureCommand($"AU{suffix}", "Unidad pedido", 0));
            warehouseId = (await service.CreateWarehouseAsync(
                new CreateWarehouseCommand($"AW{suffix}", "Almacén pedido"))).Id;
            var material = await service.CreateMaterialAsync(
                new CreateMaterialCommand($"AM{suffix}", "Material pedido", unit.Id, 1m, "EUR", null));
            var supplier = await service.CreateSupplierAsync(
                new CreatePartyCommand(
                    $"Proveedor {suffix}",
                    $"B{suffix}",
                    "Calle 1",
                    null,
                    "Madrid",
                    null,
                    "28001",
                    "ES",
                    null));
            await studio.CreateApprovalRuleAsync(
                new CreateApprovalRuleCommand(
                    ApprovalDocumentKinds.PurchaseOrder,
                    0m,
                    AppRoles.Gerente,
                    $"PO {suffix}"));

            UseCaller(buyer, roles: AppRoles.Admin);
            var order = await service.CreatePurchaseOrderAsync(
                new CreatePurchaseOrderCommand(
                    supplier.Id,
                    warehouseId,
                    DateOnly.FromDateTime(DateTime.UtcNow),
                    null,
                    "EUR",
                    null,
                    [new CreatePurchaseOrderLineCommand(material.Id, 3m, 2m)]));
            orderId = order.Id;
            lineId = Assert.Single(order.Lines).Id;
        }

        await using (var scope = _factory.Services.CreateAsyncScope())
        {
            UseCaller(buyer, roles: AppRoles.Admin);
            var service = scope.ServiceProvider.GetRequiredService<ILogisticsService>();
            var denied = await Assert.ThrowsAsync<LogisticsException>(() =>
                service.PostGoodsReceiptAsync(
                    new PostGoodsReceiptCommand(
                        $"gr-deny-{suffix}",
                        orderId,
                        DateOnly.FromDateTime(DateTime.UtcNow),
                        [new PostGoodsReceiptLineCommand(lineId, warehouseId, 3m)])));
            Assert.Equal("AAA-APPROVAL-0001", denied.Code);
        }

        await using (var scope = _factory.Services.CreateAsyncScope())
        {
            var studio = scope.ServiceProvider.GetRequiredService<IStudioService>();
            var pending = await studio.ListApprovalRequestsAsync();
            var request = Assert.Single(pending, value => value.DocumentId == orderId);
            UseCaller(approver, roles: AppRoles.Gerente);
            var approved = await studio.ApproveRequestAsync(
                request.Id,
                new DecideApprovalCommand(approver, [AppRoles.Gerente]));
            Assert.Equal("Approved", approved.Status);
        }

        await using (var scope = _factory.Services.CreateAsyncScope())
        {
            UseCaller(buyer, roles: AppRoles.Admin);
            var service = scope.ServiceProvider.GetRequiredService<ILogisticsService>();
            var posted = await service.PostGoodsReceiptAsync(
                new PostGoodsReceiptCommand(
                    $"gr-ok-{suffix}",
                    orderId,
                    DateOnly.FromDateTime(DateTime.UtcNow),
                    [new PostGoodsReceiptLineCommand(lineId, warehouseId, 3m)]));
            Assert.NotEmpty(posted.MovementIds);
        }
    }

    [SkippableFact]
    public async Task Three_Way_Match_Rejects_Mismatch_And_Accepts_Aligned_Lines()
    {
        DatabaseAvailability.SkipIfUnavailable(_databaseAvailable);
        UseCaller(null);

        var suffix = Guid.CreateVersion7().ToString("N")[..6].ToUpperInvariant();
        Guid supplierId;
        Guid orderId;
        Guid lineId;
        Guid receiptId;
        await using (var scope = _factory.Services.CreateAsyncScope())
        {
            var service = scope.ServiceProvider.GetRequiredService<ILogisticsService>();
            var unit = await service.CreateUnitOfMeasureAsync(
                new CreateUnitOfMeasureCommand($"TU{suffix}", "Unidad triple", 0));
            var warehouse = await service.CreateWarehouseAsync(
                new CreateWarehouseCommand($"TW{suffix}", "Almacén triple"));
            var material = await service.CreateMaterialAsync(
                new CreateMaterialCommand($"TM{suffix}", "Material triple", unit.Id, 1m, "EUR", null));
            supplierId = (await service.CreateSupplierAsync(
                new CreatePartyCommand(
                    $"Proveedor T {suffix}",
                    $"T{suffix}",
                    "Calle 2",
                    null,
                    "Madrid",
                    null,
                    "28002",
                    "ES",
                    null))).Id;
            var order = await service.CreatePurchaseOrderAsync(
                new CreatePurchaseOrderCommand(
                    supplierId,
                    warehouse.Id,
                    DateOnly.FromDateTime(DateTime.UtcNow),
                    null,
                    "EUR",
                    null,
                    [new CreatePurchaseOrderLineCommand(material.Id, 4m, 2.5m)]));
            orderId = order.Id;
            lineId = Assert.Single(order.Lines).Id;
            var receipt = await service.PostGoodsReceiptAsync(
                new PostGoodsReceiptCommand(
                    $"gr-3w-{suffix}",
                    orderId,
                    DateOnly.FromDateTime(DateTime.UtcNow),
                    [new PostGoodsReceiptLineCommand(lineId, warehouse.Id, 4m)]));
            receiptId = receipt.DocumentId;
        }

        await using var scopeMatch = _factory.Services.CreateAsyncScope();
        var studio = scopeMatch.ServiceProvider.GetRequiredService<IStudioService>();
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var skewed = await studio.CreateSupplierInvoiceStubAsync(
            new CreateSupplierInvoiceStubCommand(
                supplierId,
                orderId,
                36m,
                "EUR",
                today,
                [new SupplierInvoiceLineInput(lineId, 4m, 9m)]));
        var mismatch = await Assert.ThrowsAsync<LogisticsException>(() =>
            studio.CreateThreeWayMatchAsync(
                new CreateThreeWayMatchCommand(
                    orderId,
                    receiptId,
                    skewed.Id,
                    0m,
                    0m,
                    0m,
                    null)));
        Assert.Equal("AAA-STU-0213", mismatch.Code);

        var aligned = await studio.CreateSupplierInvoiceStubAsync(
            new CreateSupplierInvoiceStubCommand(
                supplierId,
                orderId,
                10m,
                "EUR",
                today,
                [new SupplierInvoiceLineInput(lineId, 4m, 2.5m)]));
        var matched = await studio.CreateThreeWayMatchAsync(
            new CreateThreeWayMatchCommand(
                orderId,
                receiptId,
                aligned.Id,
                0m,
                0m,
                0m,
                "cuadra"));
        Assert.True(matched.Matched);
        Assert.Equal(10m, matched.PoAmount);
        Assert.Equal(10m, matched.GrAmount);
        Assert.Equal(10m, matched.InvoiceAmount);
    }

    [SkippableFact]
    public async Task Calidad_Cannot_Post_Opening_But_Can_Adjust()
    {
        DatabaseAvailability.SkipIfUnavailable(_databaseAvailable);
        UseCaller(null);

        var suffix = Guid.CreateVersion7().ToString("N")[..6].ToUpperInvariant();
        Guid warehouseId;
        Guid openedMaterial;
        Guid adjustedMaterial;
        Guid companyId;
        Guid plantId;
        await using (var scope = _factory.Services.CreateAsyncScope())
        {
            var service = scope.ServiceProvider.GetRequiredService<ILogisticsService>();
            var industrial = scope.ServiceProvider.GetRequiredService<IIndustrialLogisticsService>();
            var studio = scope.ServiceProvider.GetRequiredService<IStudioService>();
            companyId = (await industrial.CreateCompanyAsync(
                new CreateCompanyCommand($"QC{suffix}", $"Sociedad {suffix}", $"Q{suffix}", "EUR"))).Id;
            plantId = (await studio.CreatePlantAsync(
                new CreatePlantCommand(companyId, $"QP{suffix}", "Planta calidad"))).Id;
            var planter = Guid.CreateVersion7();
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            db.UserOrgContexts.Add(new UserOrgContext(planter, companyId, plantId));
            await db.SaveChangesAsync();
            UseCaller(planter, roles: AppRoles.Admin);
            var unit = await service.CreateUnitOfMeasureAsync(
                new CreateUnitOfMeasureCommand($"QU{suffix}", "Unidad calidad", 0));
            warehouseId = (await service.CreateWarehouseAsync(
                new CreateWarehouseCommand($"QW{suffix}", "Almacén calidad"))).Id;
            openedMaterial = (await service.CreateMaterialAsync(
                new CreateMaterialCommand($"QO{suffix}", "Apertura calidad", unit.Id, 1m, "EUR", null))).Id;
            adjustedMaterial = (await service.CreateMaterialAsync(
                new CreateMaterialCommand($"QA{suffix}", "Ajuste calidad", unit.Id, 1m, "EUR", null))).Id;
            UseCaller(null);
        }

        using var admin = _factory.CreateClient();
        var adminToken = await LoginAsync(admin, "phase4-admin", "phase4-integration-password");
        admin.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", adminToken);
        var userName = $"calidad-{suffix}".ToLowerInvariant();
        using var created = await admin.PostAsJsonAsync(
            ApiRoutes.InternalUsers,
            new CreateInternalUserRequest(userName, "CalidadLocalDev2026!", [AppRoles.Calidad]));
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var calidadUser = await created.Content.ReadFromJsonAsync<CreateInternalUserResponse>();
        Assert.NotNull(calidadUser);
        await using (var scope = _factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            db.UserOrgContexts.Add(new UserOrgContext(calidadUser.Id, companyId, plantId));
            await db.SaveChangesAsync();
        }

        using var calidad = _factory.CreateClient();
        var calidadToken = await LoginAsync(calidad, userName, "CalidadLocalDev2026!");
        calidad.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", calidadToken);

        using var opening = await PostAdjustmentAsync(
            calidad,
            openedMaterial,
            warehouseId,
            5m,
            "Opening",
            $"open-{suffix}");
        Assert.Equal(HttpStatusCode.Forbidden, opening.StatusCode);
        Assert.Equal("AAA-ADJUSTMENT-0004", await ProblemCodeAsync(opening));

        using var adjustment = await PostAdjustmentAsync(
            calidad,
            adjustedMaterial,
            warehouseId,
            2m,
            "Adjustment",
            $"adj-{suffix}");
        Assert.Equal(HttpStatusCode.OK, adjustment.StatusCode);

        using var adminOpening = await PostAdjustmentAsync(
            admin,
            openedMaterial,
            warehouseId,
            5m,
            "Opening",
            $"open-admin-{suffix}");
        Assert.Equal(HttpStatusCode.OK, adminOpening.StatusCode);

        await using var scopeCheck = _factory.Services.CreateAsyncScope();
        var stock = await scopeCheck.ServiceProvider.GetRequiredService<ILogisticsService>().GetStockAsync();
        Assert.Equal(5m, stock.Where(value => value.MaterialId == openedMaterial && value.WarehouseId == warehouseId).Sum(value => value.Quantity));
        Assert.Equal(2m, stock.Where(value => value.MaterialId == adjustedMaterial && value.WarehouseId == warehouseId).Sum(value => value.Quantity));
    }

    [SkippableFact]
    public async Task Production_Complete_Posts_Bom_And_Finished_Goods_Once()
    {
        DatabaseAvailability.SkipIfUnavailable(_databaseAvailable);
        UseCaller(null);

        var suffix = Guid.CreateVersion7().ToString("N")[..6].ToUpperInvariant();
        var first = Guid.CreateVersion7();
        var second = Guid.CreateVersion7();
        Guid componentId;
        Guid finishedId;
        Guid warehouseId;
        Guid orderId;
        string unitCode;

        await using (var scope = _factory.Services.CreateAsyncScope())
        {
            var service = scope.ServiceProvider.GetRequiredService<ILogisticsService>();
            var studio = scope.ServiceProvider.GetRequiredService<IStudioService>();
            var unit = await service.CreateUnitOfMeasureAsync(
                new CreateUnitOfMeasureCommand($"PU{suffix}", "Unidad OF", 0));
            unitCode = unit.Code;
            warehouseId = (await service.CreateWarehouseAsync(
                new CreateWarehouseCommand($"PW{suffix}", "Almacén OF"))).Id;
            componentId = (await service.CreateMaterialAsync(
                new CreateMaterialCommand($"PC{suffix}", "Componente", unit.Id, 1m, "EUR", null))).Id;
            finishedId = (await service.CreateMaterialAsync(
                new CreateMaterialCommand($"PF{suffix}", "Terminado", unit.Id, 1m, "EUR", null))).Id;
            await service.PostAdjustmentAsync(
                new PostAdjustmentCommand(
                    $"comp-{suffix}",
                    componentId,
                    warehouseId,
                    5m,
                    StockMovementType.Adjustment,
                    "Alta componente"));
            var bom = await studio.CreateBomAsync(
                new CreateBomCommand(
                    $"BOM{suffix}",
                    finishedId,
                    "Lista",
                    [new CreateBomComponentCommand(componentId, 1m, unitCode)]));
            var order = await studio.CreateProductionOrderAsync(
                new CreateProductionOrderCommand(finishedId, bom.Id, null, 2m, unitCode, warehouseId));
            orderId = order.Id;
            await studio.ReleaseProductionOrderAsync(orderId);
        }

        await using (var scope = _factory.Services.CreateAsyncScope())
        {
            UseCaller(first, roles: AppRoles.Admin);
            var studio = scope.ServiceProvider.GetRequiredService<IStudioService>();
            var completed = await studio.CompleteProductionOrderAsync(orderId);
            Assert.Equal("Completed", completed.Status);
        }

        await using (var scope = _factory.Services.CreateAsyncScope())
        {
            UseCaller(second, roles: AppRoles.Admin);
            var studio = scope.ServiceProvider.GetRequiredService<IStudioService>();
            var again = await studio.CompleteProductionOrderAsync(orderId);
            Assert.Equal("Completed", again.Status);
            var stock = await scope.ServiceProvider.GetRequiredService<ILogisticsService>().GetStockAsync();
            Assert.Equal(3m, stock.Where(value => value.MaterialId == componentId && value.WarehouseId == warehouseId).Sum(value => value.Quantity));
            Assert.Equal(2m, stock.Where(value => value.MaterialId == finishedId && value.WarehouseId == warehouseId).Sum(value => value.Quantity));
        }
    }

    [SkippableFact]
    public async Task Plant_User_Cannot_List_Or_Prepare_Another_Plants_Documents()
    {
        DatabaseAvailability.SkipIfUnavailable(_databaseAvailable);
        UseCaller(null);

        var suffix = Guid.CreateVersion7().ToString("N")[..6].ToUpperInvariant();
        await using var scope = _factory.Services.CreateAsyncScope();
        var service = scope.ServiceProvider.GetRequiredService<ILogisticsService>();
        var extended = scope.ServiceProvider.GetRequiredService<IExtendedLogisticsService>();
        var industrial = scope.ServiceProvider.GetRequiredService<IIndustrialLogisticsService>();
        var studio = scope.ServiceProvider.GetRequiredService<IStudioService>();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();

        var company = await industrial.CreateCompanyAsync(
            new CreateCompanyCommand($"SC{suffix}", $"Sociedad {suffix}", $"S{suffix}", "EUR"));
        var plantA = await studio.CreatePlantAsync(
            new CreatePlantCommand(company.Id, $"A{suffix}", "Planta A"));
        var plantB = await studio.CreatePlantAsync(
            new CreatePlantCommand(company.Id, $"B{suffix}", "Planta B"));
        var userA = Guid.CreateVersion7();
        var userB = Guid.CreateVersion7();
        db.UserOrgContexts.Add(new UserOrgContext(userA, company.Id, plantA.Id));
        db.UserOrgContexts.Add(new UserOrgContext(userB, company.Id, plantB.Id));
        await db.SaveChangesAsync();

        UseCaller(userA, roles: AppRoles.Almacen);
        var warehouseA = (await service.CreateWarehouseAsync(
            new CreateWarehouseCommand($"WA{suffix}", "Almacén A"))).Id;
        UseCaller(userB, roles: AppRoles.Almacen);
        var warehouseB = (await service.CreateWarehouseAsync(
            new CreateWarehouseCommand($"WB{suffix}", "Almacén B"))).Id;
        Assert.True(await db.PlantWarehouses.AnyAsync(value =>
            value.WarehouseId == warehouseA && value.PlantId == plantA.Id));
        Assert.True(await db.PlantWarehouses.AnyAsync(value =>
            value.WarehouseId == warehouseB && value.PlantId == plantB.Id));

        UseCaller(null);
        var unit = await service.CreateUnitOfMeasureAsync(
            new CreateUnitOfMeasureCommand($"SU{suffix}", "Unidad alcance", 0));
        var material = await service.CreateMaterialAsync(
            new CreateMaterialCommand($"SM{suffix}", "Material alcance", unit.Id, 1m, "EUR", null));
        var customer = await service.CreateCustomerAsync(
            new CreatePartyCommand(
                $"Cliente {suffix}",
                $"C{suffix}",
                "Calle 1",
                null,
                "Madrid",
                null,
                "28001",
                "ES",
                null));
        var supplier = await service.CreateSupplierAsync(
            new CreatePartyCommand(
                $"Proveedor {suffix}",
                $"P{suffix}",
                "Calle 2",
                null,
                "Madrid",
                null,
                "28001",
                "ES",
                null));
        var salesOrder = await service.CreateSalesOrderAsync(
            new CreateSalesOrderCommand(
                customer.Id,
                warehouseA,
                DateOnly.FromDateTime(DateTime.UtcNow.AddDays(2)),
                "EUR",
                null,
                [new CreateSalesOrderLineCommand(material.Id, 1m)]));
        await service.ConfirmSalesOrderAsync(salesOrder.Id, $"confirm-{suffix}");
        var purchaseOrder = await service.CreatePurchaseOrderAsync(
            new CreatePurchaseOrderCommand(
                supplier.Id,
                warehouseA,
                DateOnly.FromDateTime(DateTime.UtcNow),
                null,
                "EUR",
                null,
                [new CreatePurchaseOrderLineCommand(material.Id, 1m, 1m)]));

        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var posted = DateTimeOffset.UtcNow;
        var deliveryId = Guid.CreateVersion7();
        var receiptId = Guid.CreateVersion7();
        await using (var insert = await db.Database.BeginTransactionAsync())
        {
            await db.Database.ExecuteSqlRawAsync(
                "SELECT set_config('app.customer_id', '', true)");
            await db.Database.ExecuteSqlInterpolatedAsync($"""
                INSERT INTO deliveries (
                    id, number, sales_order_id, customer_id, default_warehouse_id,
                    document_date, posted_utc, delivery_address_snapshot)
                VALUES (
                    {deliveryId}, {"DN" + suffix}, {salesOrder.Id}, {customer.Id}, {warehouseA},
                    {today}, {posted}, {"Calle 1"})
                """);
            await db.Database.ExecuteSqlInterpolatedAsync($"""
                INSERT INTO goods_receipts (
                    id, number, purchase_order_id, supplier_id, default_warehouse_id,
                    document_date, posted_utc)
                VALUES (
                    {receiptId}, {"GR" + suffix}, {purchaseOrder.Id}, {supplier.Id}, {warehouseA},
                    {today}, {posted})
                """);
            await insert.CommitAsync();
        }

        UseCaller(userB, roles: AppRoles.Almacen);
        var foreignDeliveries = await service.ListDeliveriesAsync();
        var foreignReceipts = await service.ListGoodsReceiptsAsync();
        Assert.DoesNotContain(foreignDeliveries, value => value.Id == deliveryId);
        Assert.DoesNotContain(foreignReceipts, value => value.Id == receiptId);
        var joinDenied = await Assert.ThrowsAsync<LogisticsException>(() =>
            extended.JoinPrepAsync(
                new JoinPrepCommand(salesOrder.Id, PrepLockMode.Open),
                userB,
                "planta-b"));
        Assert.Equal("AAA-SCOPE-0001", joinDenied.Code);
        var markDenied = await Assert.ThrowsAsync<LogisticsException>(() =>
            extended.MarkPreparedAsync(salesOrder.Id, userB));
        Assert.Equal("AAA-SCOPE-0001", markDenied.Code);
        var picksDenied = await Assert.ThrowsAsync<LogisticsException>(() =>
            extended.ListPrepPicksAsync(salesOrder.Id));
        Assert.Equal("AAA-SCOPE-0001", picksDenied.Code);

        var stranger = Guid.CreateVersion7();
        UseCaller(stranger, roles: AppRoles.Almacen);
        Assert.Empty(await service.ListDeliveriesAsync());
        Assert.Empty(await service.ListGoodsReceiptsAsync());

        UseCaller(userA, roles: AppRoles.Almacen);
        var ownDeliveries = await service.ListDeliveriesAsync();
        var ownReceipts = await service.ListGoodsReceiptsAsync();
        Assert.Contains(ownDeliveries, value => value.Id == deliveryId);
        Assert.Contains(ownReceipts, value => value.Id == receiptId);
        var sessions = await extended.JoinPrepAsync(
            new JoinPrepCommand(salesOrder.Id, PrepLockMode.Open),
            userA,
            "planta-a");
        Assert.NotEmpty(sessions);
    }

    private static async Task<string> LoginAsync(HttpClient client, string userName, string password)
    {
        using var response = await client.PostAsJsonAsync(
            ApiRoutes.InternalLogin,
            new LoginRequest(userName, password));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var payload = await response.Content.ReadFromJsonAsync<LoginResponse>();
        Assert.NotNull(payload);
        return payload.AccessToken;
    }

    private static Task<HttpResponseMessage> PostAdjustmentAsync(
        HttpClient client,
        Guid materialId,
        Guid warehouseId,
        decimal quantity,
        string type,
        string idempotencyKey)
    {
        var request = new HttpRequestMessage(
            HttpMethod.Post,
            ApiRoutes.InternalStockAdjustments)
        {
            Content = JsonContent.Create(
                new PostAdjustmentRequest(materialId, warehouseId, quantity, type, "test")),
        };
        request.Headers.TryAddWithoutValidation("Idempotency-Key", idempotencyKey);
        return client.SendAsync(request);
    }

    private static async Task<string?> ProblemCodeAsync(HttpResponseMessage response)
    {
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        if (document.RootElement.TryGetProperty("code", out var code))
        {
            return code.GetString();
        }

        return null;
    }

    private static MemoryStream OpeningWorkbook(string materialCode, string warehouseCode, decimal quantity)
    {
        var sheet = $"""
            <?xml version="1.0" encoding="UTF-8" standalone="yes"?>
            <worksheet xmlns="http://schemas.openxmlformats.org/spreadsheetml/2006/main">
              <sheetData>
                <row r="1">
                  <c r="A1" t="inlineStr"><is><t>code</t></is></c>
                  <c r="B1" t="inlineStr"><is><t>description</t></is></c>
                  <c r="C1" t="inlineStr"><is><t>warehouse</t></is></c>
                  <c r="D1" t="inlineStr"><is><t>qty</t></is></c>
                </row>
                <row r="2">
                  <c r="A2" t="inlineStr"><is><t>{materialCode}</t></is></c>
                  <c r="B2" t="inlineStr"><is><t>Apertura</t></is></c>
                  <c r="C2" t="inlineStr"><is><t>{warehouseCode}</t></is></c>
                  <c r="D2" t="inlineStr"><is><t>{quantity.ToString(CultureInfo.InvariantCulture)}</t></is></c>
                </row>
              </sheetData>
            </worksheet>
            """;
        var stream = new MemoryStream();
        using (var zip = new ZipArchive(stream, ZipArchiveMode.Create, leaveOpen: true))
        {
            WriteZip(zip, "[Content_Types].xml", """
                <?xml version="1.0" encoding="UTF-8" standalone="yes"?>
                <Types xmlns="http://schemas.openxmlformats.org/package/2006/content-types">
                  <Default Extension="rels" ContentType="application/vnd.openxmlformats-package.relationships+xml"/>
                  <Default Extension="xml" ContentType="application/xml"/>
                  <Override PartName="/xl/workbook.xml" ContentType="application/vnd.openxmlformats-officedocument.spreadsheetml.sheet.main+xml"/>
                  <Override PartName="/xl/worksheets/sheet1.xml" ContentType="application/vnd.openxmlformats-officedocument.spreadsheetml.worksheet+xml"/>
                </Types>
                """);
            WriteZip(zip, "_rels/.rels", """
                <?xml version="1.0" encoding="UTF-8" standalone="yes"?>
                <Relationships xmlns="http://schemas.openxmlformats.org/package/2006/relationships">
                  <Relationship Id="rId1" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/officeDocument" Target="xl/workbook.xml"/>
                </Relationships>
                """);
            WriteZip(zip, "xl/workbook.xml", """
                <?xml version="1.0" encoding="UTF-8" standalone="yes"?>
                <workbook xmlns="http://schemas.openxmlformats.org/spreadsheetml/2006/main" xmlns:r="http://schemas.openxmlformats.org/officeDocument/2006/relationships">
                  <sheets><sheet name="Apertura" sheetId="1" r:id="rId1"/></sheets>
                </workbook>
                """);
            WriteZip(zip, "xl/_rels/workbook.xml.rels", """
                <?xml version="1.0" encoding="UTF-8" standalone="yes"?>
                <Relationships xmlns="http://schemas.openxmlformats.org/package/2006/relationships">
                  <Relationship Id="rId1" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/worksheet" Target="worksheets/sheet1.xml"/>
                </Relationships>
                """);
            WriteZip(zip, "xl/worksheets/sheet1.xml", sheet);
        }

        stream.Position = 0;
        return stream;
    }

    private static void WriteZip(ZipArchive zip, string name, string content)
    {
        var entry = zip.CreateEntry(name);
        using var writer = new StreamWriter(entry.Open(), new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
        writer.Write(content);
    }

    private async Task<PostingResult> PostCountAsync(string key, Guid countId)
    {
        await using var scope = _factory.Services.CreateAsyncScope();
        var service = scope.ServiceProvider.GetRequiredService<ILogisticsService>();
        return await service.PostInventoryCountAsync(key, countId);
    }

    private static async Task<(PostingResult? Result, Exception? Error)> ObserveAsync(
        Task<PostingResult> task)
    {
        try
        {
            return (await task, null);
        }
        catch (Exception exception)
        {
            return (null, exception);
        }
    }

    private void UseCaller(Guid? userId, Guid? customerId = null, params string[] roles)
    {
        var accessor = _factory.Services.GetRequiredService<IHttpContextAccessor>();
        if (userId is null && customerId is null)
        {
            accessor.HttpContext = null;
            return;
        }

        var claims = new List<Claim>();
        if (userId is Guid id)
        {
            claims.Add(new Claim(JwtClaimNames.Subject, id.ToString("D")));
        }

        if (customerId is Guid customer)
        {
            claims.Add(new Claim(JwtClaimNames.CustomerId, customer.ToString("D")));
        }

        foreach (var role in roles)
        {
            claims.Add(new Claim(ClaimTypes.Role, role));
        }

        accessor.HttpContext = new DefaultHttpContext
        {
            User = new ClaimsPrincipal(new ClaimsIdentity(claims, authenticationType: "Test")),
        };
    }

    private sealed class LogisticsApiFactory : WebApplicationFactory<Program>
    {
        private const string BaseConnectionString =
            "Host=127.0.0.1;Port=5432;Database=aaalogistics;Username=aaa_app;Password=aaa_dev_only_change_me";

        private readonly string _schemaName = string.Create(
            CultureInfo.InvariantCulture,
            $"integration_{Guid.CreateVersion7():N}");

        private readonly string _runtimeDirectory = Path.Combine(
            Path.GetTempPath(),
            "aaa-logistics-tests",
            Guid.CreateVersion7().ToString("N", CultureInfo.InvariantCulture));

        private readonly Dictionary<string, string?> _originalEnvironment =
            new(StringComparer.Ordinal);

        public LogisticsApiFactory()
        {
            FulfillmentCode = ("PF" + Guid.CreateVersion7().ToString("N")[..6]).ToUpperInvariant();
            SetEnvironment(
                "ConnectionStrings__Default",
                $"{BaseConnectionString};Search Path={_schemaName};Pooling=false");
            SetEnvironment("FirstBoot__AdminUserName", "phase4-admin");
            SetEnvironment(
                "FirstBoot__AdminPassword",
                "phase4-integration-password");
            SetEnvironment(
                "Jwt__SigningKeyPath",
                Path.Combine(_runtimeDirectory, "jwt.key"));
            SetEnvironment(
                "Audit__PiiMasterKeyPath",
                Path.Combine(_runtimeDirectory, "pii-master.key"));
            SetEnvironment(
                "Backups__Directory",
                Path.Combine(_runtimeDirectory, "backups"));
            SetEnvironment(
                "Backups__EncryptionKeyPath",
                Path.Combine(_runtimeDirectory, "backup.key"));
            SetEnvironment("Demo__AllowSeed", "true");
            SetEnvironment("Email__Mode", "Disabled");
            SetEnvironment("Portal__FulfillmentWarehouseCode", FulfillmentCode);
            SetEnvironment(
                AAALogistics.Host.Hosting.SingleInstanceLock.DisableEnvironmentVariable,
                "true");
        }

        public string FulfillmentCode { get; }

        public async Task PrepareDatabaseAsync()
        {
            await using var connection =
                new NpgsqlConnection($"{BaseConnectionString};Pooling=false");
            await connection.OpenAsync();
            using var commandBuilder = new NpgsqlCommandBuilder();
            var quotedSchema = commandBuilder.QuoteIdentifier(_schemaName);
            await using var command = new NpgsqlCommand(
                $"CREATE SCHEMA {quotedSchema}",
                connection);
            await command.ExecuteNonQueryAsync();
            await using var grant = new NpgsqlCommand(
                $"""
                DO $grant$
                BEGIN
                  IF EXISTS (SELECT 1 FROM pg_roles WHERE rolname = 'aaa_owner') THEN
                    EXECUTE 'GRANT USAGE, CREATE ON SCHEMA {quotedSchema} TO aaa_owner';
                  END IF;
                END
                $grant$;
                """,
                connection);
            await grant.ExecuteNonQueryAsync();
        }

        public async Task CleanupAsync()
        {
            try
            {
                NpgsqlConnection.ClearAllPools();
                await using var connection =
                    new NpgsqlConnection($"{BaseConnectionString};Pooling=false");
                await connection.OpenAsync();
                using var commandBuilder = new NpgsqlCommandBuilder();
                var quotedSchema = commandBuilder.QuoteIdentifier(_schemaName);
                await using var command = new NpgsqlCommand(
                    $"DROP SCHEMA IF EXISTS {quotedSchema} CASCADE",
                    connection);
                await command.ExecuteNonQueryAsync();
            }
            finally
            {
                foreach (var (name, value) in _originalEnvironment)
                {
                    Environment.SetEnvironmentVariable(name, value);
                }

                if (Directory.Exists(_runtimeDirectory))
                {
                    Directory.Delete(_runtimeDirectory, recursive: true);
                }
            }
        }

        private void SetEnvironment(string name, string value)
        {
            _originalEnvironment[name] = Environment.GetEnvironmentVariable(name);
            Environment.SetEnvironmentVariable(name, value);
        }
    }
}
