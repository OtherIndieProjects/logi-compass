using AAALogistics.Application.Abstractions;
using AAALogistics.Application.Logistics;
using AAALogistics.Domain.Catalog;
using AAALogistics.Domain.Floor;
using AAALogistics.Domain.Inventory;
using AAALogistics.Domain.Studio;
using AAALogistics.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace AAALogistics.Infrastructure.Logistics;

public sealed class FloorService(
    ApplicationDbContext db,
    IClock clock,
    ILogisticsService logistics,
    IStudioService studio) : IFloorService
{
    private static readonly TimeSpan PresenceTtl = TimeSpan.FromSeconds(90);

    public async Task HeartbeatAsync(
        Guid userId,
        string department,
        string clientApp,
        Guid? plantId,
        CancellationToken cancellationToken = default)
    {
        var row = await db.FloorPresences
            .SingleOrDefaultAsync(value => value.UserId == userId, cancellationToken);
        if (row is null)
        {
            db.FloorPresences.Add(new FloorPresence(
                userId,
                department,
                clientApp,
                plantId,
                clock.UtcNow));
        }
        else
        {
            row.Replace(department, clientApp, plantId, clock.UtcNow);
        }

        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task<FloorCardView?> GetMyCardAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        var profile = await db.EmployeeProfiles
            .AsNoTracking()
            .FirstOrDefaultAsync(value => value.UserId == userId, cancellationToken);
        if (profile is null || !profile.IsActive)
        {
            return null;
        }

        return new FloorCardView(profile.EmployeeNumber, profile.DisplayName, profile.Department);
    }

    public async Task<IReadOnlyCollection<FloorPresenceView>> ListPresenceAsync(
        Guid viewerUserId,
        CancellationToken cancellationToken = default)
    {
        var profile = await db.EmployeeProfiles
            .AsNoTracking()
            .FirstOrDefaultAsync(value => value.UserId == viewerUserId, cancellationToken);
        var viewer = profile?.Department;
        var cutoff = clock.UtcNow - PresenceTtl;
        var rows = await db.FloorPresences
            .AsNoTracking()
            .Where(value => value.SeenUtc >= cutoff)
            .ToListAsync(cancellationToken);
        return rows
            .Where(value => FloorPresenceRules.Visible(viewer, value.Department, value.ClientApp))
            .Select(value => new FloorPresenceView(
                value.UserId,
                value.Department,
                value.ClientApp,
                value.PlantId,
                value.SeenUtc))
            .ToArray();
    }

    public async Task<Guid> ConfirmProductionAsync(
        ConfirmProductionCommand command,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(command);
        if (string.IsNullOrWhiteSpace(command.IdempotencyKey))
        {
            throw Validation("AAA-PP-0001", "La clave de idempotencia es obligatoria.");
        }

        var previous = await db.FloorAttributes
            .AsNoTracking()
            .FirstOrDefaultAsync(
                value =>
                    value.DocumentType == "production-confirm"
                    && value.Code == "idempotency"
                    && value.Value == command.IdempotencyKey.Trim(),
                cancellationToken);
        if (previous is not null)
        {
            return previous.DocumentId;
        }

        var order = await db.ProductionOrders
            .SingleOrDefaultAsync(value => value.Id == command.ProductionOrderId, cancellationToken)
            ?? throw NotFound("AAA-PP-0002", "La orden de fabricación no existe.");
        if (order.Status != ProductionOrderStatus.Released)
        {
            throw Validation("AAA-PP-0003", "La orden tiene que estar liberada.");
        }

        if (order.WarehouseId is null)
        {
            throw Validation("AAA-PP-0004", "La orden no tiene almacén.");
        }

        var already = await db.ProductionConfirmations
            .Where(value => value.ProductionOrderId == order.Id)
            .ToListAsync(cancellationToken);
        var postedGood = already.Sum(value => value.GoodQuantity);
        var remaining = order.Quantity - postedGood;
        try
        {
            FloorProduction.EnsurePart(remaining, command.GoodQuantity, command.ScrapQuantity);
        }
        catch (InvalidOperationException exception)
        {
            throw Validation("AAA-PP-0005", exception.Message);
        }

        var confirmation = new ProductionConfirmation(
            order.Id,
            command.GoodQuantity,
            command.ScrapQuantity,
            command.LotCode,
            command.Expiry,
            command.OutputLocationId,
            command.SetupMinutes,
            command.RunMinutes,
            clock.UtcNow,
            command.ComponentLocationId,
            command.ComponentLotCode);
        db.ProductionConfirmations.Add(confirmation);
        db.FloorAttributes.Add(new FloorAttribute(
            "production-confirm",
            confirmation.Id,
            "idempotency",
            command.IdempotencyKey.Trim()));
        await db.SaveChangesAsync(cancellationToken);

        var located = confirmation.OutputLocationId is not null
            || confirmation.ComponentLocationId is not null;
        var anyLocated = located || already.Any(value =>
            value.OutputLocationId is not null || value.ComponentLocationId is not null);
        if (!anyLocated
            && FloorProduction.ClosesOrder(remaining, command.GoodQuantity, command.ScrapQuantity))
        {
            await studio.CompleteProductionOrderAsync(order.Id, cancellationToken);
            return confirmation.Id;
        }

        if (!located)
        {
            return confirmation.Id;
        }

        var lines = new List<PostAdjustmentBatchLine>();
        Guid? lotId = null;
        if (!string.IsNullOrWhiteSpace(command.LotCode))
        {
            var code = UnitOfMeasure.NormalizeCode(command.LotCode, 40);
            var lot = await db.Lots.SingleOrDefaultAsync(
                value => value.MaterialId == order.MaterialId && value.Code == code,
                cancellationToken);
            if (lot is null)
            {
                lot = new Lot(order.MaterialId, code, command.Expiry, clock.UtcNow);
                lot.SetTraceDates(command.ProductionDate, command.BestBefore);
                db.Lots.Add(lot);
                await db.SaveChangesAsync(cancellationToken);
            }
            else
            {
                lot.SetTraceDates(command.ProductionDate, command.BestBefore);
            }

            lotId = lot.Id;
        }

        if (command.GoodQuantity > 0)
        {
            lines.Add(new PostAdjustmentBatchLine(
                order.MaterialId,
                command.GoodQuantity,
                $"OF {order.Number} producto terminado",
                command.OutputLocationId,
                lotId));
        }

        if (order.BomId is Guid bomId && confirmation.ComponentLocationId is Guid componentLocation)
        {
            var components = await db.BomComponents
                .AsNoTracking()
                .Where(value => value.BomId == bomId)
                .ToListAsync(cancellationToken);
            var consumed = command.GoodQuantity + command.ScrapQuantity;
            foreach (var component in components)
            {
                lines.Add(new PostAdjustmentBatchLine(
                    component.ComponentMaterialId,
                    -component.Quantity * consumed,
                    $"OF {order.Number} consumo",
                    componentLocation,
                    null));
            }
        }

        if (lines.Count > 0)
        {
            await logistics.PostAdjustmentBatchAsync(
                new PostAdjustmentBatchCommand(
                    command.IdempotencyKey.Trim(),
                    order.WarehouseId.Value,
                    lines),
                cancellationToken);
        }

        if (FloorProduction.ClosesOrder(remaining, command.GoodQuantity, command.ScrapQuantity))
        {
            var tracked = await db.ProductionOrders
                .SingleAsync(value => value.Id == order.Id, cancellationToken);
            tracked.Complete();
            await db.SaveChangesAsync(cancellationToken);
        }

        return confirmation.Id;
    }

    public async Task<Guid> RecordInspectionAsync(
        RecordInspectionCommand command,
        CancellationToken cancellationToken = default)
    {
        var row = new InspectionResult(
            command.CharacteristicId,
            command.LotId,
            command.Passed,
            command.Note,
            clock.UtcNow);
        db.InspectionResults.Add(row);
        await db.SaveChangesAsync(cancellationToken);
        return row.Id;
    }

    public async Task<Guid> AnnounceArrivalAsync(
        AnnounceArrivalCommand command,
        CancellationToken cancellationToken = default)
    {
        var row = new InboundArrival(
            command.WarehouseId,
            command.CarrierId,
            command.PurchaseOrderId,
            command.ExpectedDate,
            command.Note,
            clock.UtcNow);
        db.InboundArrivals.Add(row);
        await db.SaveChangesAsync(cancellationToken);
        return row.Id;
    }

    public async Task MarkArrivalAsync(Guid arrivalId, CancellationToken cancellationToken = default)
    {
        var row = await db.InboundArrivals
            .SingleOrDefaultAsync(value => value.Id == arrivalId, cancellationToken)
            ?? throw NotFound("AAA-IN-0001", "El aviso de llegada no existe.");
        row.MarkArrived();
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task SetAttributeAsync(
        SetFloorAttributeCommand command,
        CancellationToken cancellationToken = default)
    {
        db.FloorAttributes.Add(new FloorAttribute(
            command.DocumentType,
            command.DocumentId,
            command.Code,
            command.Value));
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task SetWarehouseDepartmentAsync(
        Guid warehouseId,
        string? department,
        CancellationToken cancellationToken = default)
    {
        var warehouse = await db.Warehouses
            .SingleOrDefaultAsync(value => value.Id == warehouseId, cancellationToken)
            ?? throw NotFound("AAA-WH-0009", "El almacén no existe.");
        warehouse.SetDepartment(department);
        await db.SaveChangesAsync(cancellationToken);
    }

    private static LogisticsException Validation(string code, string message) =>
        new(LogisticsErrorKind.Validation, code, message);

    private static LogisticsException NotFound(string code, string message) =>
        new(LogisticsErrorKind.NotFound, code, message);
}
