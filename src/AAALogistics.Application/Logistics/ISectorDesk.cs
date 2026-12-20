using AAALogistics.Domain.Handling;

namespace AAALogistics.Application.Logistics;

public sealed record AffectedStock(
    Guid MaterialId,
    Guid LotId,
    string Kind,
    Guid? DocumentId);

public interface ISectorDesk
{
    Task<MaterialHandling?> GetMaterialAsync(Guid materialId, CancellationToken cancellationToken = default);

    Task<MaterialHandling> SaveMaterialAsync(MaterialHandling profile, CancellationToken cancellationToken = default);

    Task<LocationHandling?> GetLocationAsync(Guid locationId, CancellationToken cancellationToken = default);

    Task<LocationHandling> SaveLocationAsync(LocationHandling profile, CancellationToken cancellationToken = default);

    Task SetShelfLifeAsync(Guid customerId, int? days, CancellationToken cancellationToken = default);

    Task<SensorWatch> BindSensorAsync(
        Guid deviceId,
        Guid locationId,
        int silentAfterMinutes,
        DateTimeOffset? calibratedUtc,
        CancellationToken cancellationToken = default);

    Task<ColdReading> AddReadingAsync(
        Guid sensorId,
        decimal celsius,
        decimal? humidity,
        DateTimeOffset? observedUtc,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<SensorWatch>> SilentSensorsAsync(CancellationToken cancellationToken = default);

    Task<IReadOnlyList<ColdExcursion>> ListExcursionsAsync(bool openOnly, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<AffectedStock>> AffectedAsync(Guid excursionId, CancellationToken cancellationToken = default);

    Task<ColdExcursion> CloseExcursionAsync(Guid excursionId, string disposition, CancellationToken cancellationToken = default);

    Task<ItemSerial> SetSerialAsync(
        Guid materialId,
        Guid? lotId,
        string code,
        string status,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<MaterialHandling>> DeliveryAdrAsync(Guid deliveryId, CancellationToken cancellationToken = default);
}
