using AAALogistics.Domain.Common;

namespace AAALogistics.Domain.Floor;

public sealed class FloorPresence : Entity
{
    private FloorPresence()
    {
    }

    public FloorPresence(Guid userId, string department, string clientApp, Guid? plantId, DateTimeOffset seenUtc)
    {
        UserId = userId;
        Department = FloorDepartment.Normalize(department)
            ?? throw new ArgumentException("El departamento debe ser productos o vehiculos.", nameof(department));
        ClientApp = string.IsNullOrWhiteSpace(clientApp) ? "operarios" : clientApp.Trim().ToLowerInvariant();
        PlantId = plantId;
        SeenUtc = seenUtc;
    }

    public Guid UserId { get; private set; }

    public string Department { get; private set; } = string.Empty;

    public string ClientApp { get; private set; } = string.Empty;

    public Guid? PlantId { get; private set; }

    public DateTimeOffset SeenUtc { get; private set; }

    public void Touch(DateTimeOffset seenUtc) => SeenUtc = seenUtc;

    public void Replace(string department, string clientApp, Guid? plantId, DateTimeOffset seenUtc)
    {
        Department = FloorDepartment.Normalize(department)
            ?? throw new ArgumentException("El departamento debe ser productos o vehiculos.", nameof(department));
        ClientApp = string.IsNullOrWhiteSpace(clientApp) ? "operarios" : clientApp.Trim().ToLowerInvariant();
        PlantId = plantId;
        SeenUtc = seenUtc;
    }
}

public sealed class ProductionConfirmation : Entity
{
    private ProductionConfirmation()
    {
    }

    public ProductionConfirmation(
        Guid productionOrderId,
        decimal goodQuantity,
        decimal scrapQuantity,
        string? lotCode,
        DateOnly? expiry,
        Guid? outputLocationId,
        decimal? setupMinutes,
        decimal? runMinutes,
        DateTimeOffset createdUtc,
        Guid? componentLocationId = null,
        string? componentLotCode = null)
    {
        ProductionOrderId = productionOrderId;
        GoodQuantity = goodQuantity;
        ScrapQuantity = scrapQuantity;
        LotCode = string.IsNullOrWhiteSpace(lotCode) ? null : lotCode.Trim();
        Expiry = expiry;
        OutputLocationId = outputLocationId;
        SetupMinutes = setupMinutes;
        RunMinutes = runMinutes;
        CreatedUtc = createdUtc;
        ComponentLocationId = componentLocationId is { } id && id != Guid.Empty ? id : null;
        ComponentLotCode = string.IsNullOrWhiteSpace(componentLotCode) ? null : componentLotCode.Trim();
    }

    public Guid ProductionOrderId { get; private set; }

    public decimal GoodQuantity { get; private set; }

    public decimal ScrapQuantity { get; private set; }

    public string? LotCode { get; private set; }

    public DateOnly? Expiry { get; private set; }

    public Guid? OutputLocationId { get; private set; }

    public decimal? SetupMinutes { get; private set; }

    public decimal? RunMinutes { get; private set; }

    public DateTimeOffset CreatedUtc { get; private set; }

    public Guid? ComponentLocationId { get; private set; }

    public string? ComponentLotCode { get; private set; }
}

public sealed class InspectionResult : Entity
{
    private InspectionResult()
    {
    }

    public InspectionResult(Guid characteristicId, Guid? lotId, bool passed, string? note, DateTimeOffset createdUtc)
    {
        CharacteristicId = characteristicId;
        LotId = lotId;
        Passed = passed;
        Note = string.IsNullOrWhiteSpace(note) ? null : note.Trim();
        CreatedUtc = createdUtc;
    }

    public Guid CharacteristicId { get; private set; }

    public Guid? LotId { get; private set; }

    public bool Passed { get; private set; }

    public string? Note { get; private set; }

    public DateTimeOffset CreatedUtc { get; private set; }
}

public sealed class InboundArrival : Entity
{
    private InboundArrival()
    {
    }

    public InboundArrival(
        Guid warehouseId,
        Guid? carrierId,
        Guid? purchaseOrderId,
        DateOnly expectedDate,
        string? note,
        DateTimeOffset createdUtc)
    {
        WarehouseId = warehouseId;
        CarrierId = carrierId;
        PurchaseOrderId = purchaseOrderId;
        ExpectedDate = expectedDate;
        Note = string.IsNullOrWhiteSpace(note) ? null : note.Trim();
        CreatedUtc = createdUtc;
        Status = "expected";
    }

    public Guid WarehouseId { get; private set; }

    public Guid? CarrierId { get; private set; }

    public Guid? PurchaseOrderId { get; private set; }

    public DateOnly ExpectedDate { get; private set; }

    public string? Note { get; private set; }

    public string Status { get; private set; } = "expected";

    public DateTimeOffset CreatedUtc { get; private set; }

    public void MarkArrived() => Status = "arrived";
}

public sealed class FloorAttribute : Entity
{
    private FloorAttribute()
    {
    }

    public FloorAttribute(string documentType, Guid documentId, string code, string value)
    {
        DocumentType = documentType.Trim();
        DocumentId = documentId;
        Code = code.Trim();
        Value = value.Trim();
    }

    public string DocumentType { get; private set; } = string.Empty;

    public Guid DocumentId { get; private set; }

    public string Code { get; private set; } = string.Empty;

    public string Value { get; private set; } = string.Empty;
}
