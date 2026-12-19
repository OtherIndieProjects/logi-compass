namespace AAALogistics.Application.Logistics;

public sealed record FloorCardView(
    string EmployeeNumber,
    string DisplayName,
    string Department);

public sealed record FloorPresenceView(
    Guid UserId,
    string Department,
    string ClientApp,
    Guid? PlantId,
    DateTimeOffset SeenUtc);

public sealed record ConfirmProductionCommand(
    string IdempotencyKey,
    Guid ProductionOrderId,
    decimal GoodQuantity,
    decimal ScrapQuantity,
    string? LotCode,
    DateOnly? Expiry,
    DateOnly? ProductionDate,
    DateOnly? BestBefore,
    Guid? OutputLocationId,
    Guid? ComponentLocationId,
    string? ComponentLotCode,
    decimal? SetupMinutes,
    decimal? RunMinutes);

public sealed record RecordInspectionCommand(
    Guid CharacteristicId,
    Guid? LotId,
    bool Passed,
    string? Note);

public sealed record AnnounceArrivalCommand(
    Guid WarehouseId,
    Guid? CarrierId,
    Guid? PurchaseOrderId,
    DateOnly ExpectedDate,
    string? Note);

public sealed record SetFloorAttributeCommand(
    string DocumentType,
    Guid DocumentId,
    string Code,
    string Value);

public interface IFloorService
{
    Task HeartbeatAsync(
        Guid userId,
        string department,
        string clientApp,
        Guid? plantId,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyCollection<FloorPresenceView>> ListPresenceAsync(
        Guid viewerUserId,
        CancellationToken cancellationToken = default);

    Task<Guid> ConfirmProductionAsync(
        ConfirmProductionCommand command,
        CancellationToken cancellationToken = default);

    Task<Guid> RecordInspectionAsync(
        RecordInspectionCommand command,
        CancellationToken cancellationToken = default);

    Task<Guid> AnnounceArrivalAsync(
        AnnounceArrivalCommand command,
        CancellationToken cancellationToken = default);

    Task MarkArrivalAsync(Guid arrivalId, CancellationToken cancellationToken = default);

    Task SetAttributeAsync(
        SetFloorAttributeCommand command,
        CancellationToken cancellationToken = default);

    Task SetWarehouseDepartmentAsync(
        Guid warehouseId,
        string? department,
        CancellationToken cancellationToken = default);

    Task<FloorCardView?> GetMyCardAsync(
        Guid userId,
        CancellationToken cancellationToken = default);
}
