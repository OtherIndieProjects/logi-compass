using AAALogistics.Domain.Board;

namespace AAALogistics.Application.Logistics;

public interface IOperationsBoard
{
    Task<IReadOnlyList<RegisteredDevice>> ListDevicesAsync(
        Guid? warehouseId,
        string? ownerApp,
        CancellationToken cancellationToken = default);

    Task<RegisteredDevice> RegisterDeviceAsync(
        string code,
        string kind,
        Guid warehouseId,
        string ownerApp,
        int sortOrder,
        string? endpoint,
        Guid? assignedUserId,
        CancellationToken cancellationToken = default);

    Task TouchDeviceAsync(Guid deviceId, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<DeviceWorkItem>> ListWorkAsync(
        Guid deviceId,
        CancellationToken cancellationToken = default);

    Task<DeviceWorkItem> EnqueueWorkAsync(
        Guid deviceId,
        string taskKind,
        string title,
        int position,
        Guid? sourceId,
        CancellationToken cancellationToken = default);

    Task<DeviceWorkItem> AdvanceWorkAsync(
        Guid deviceId,
        Guid itemId,
        CancellationToken cancellationToken = default);

    Task<DevicePrintJob> QueuePrintAsync(
        Guid deviceId,
        string payload,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<DevicePrintJob>> PendingPrintsAsync(
        string ownerApp,
        CancellationToken cancellationToken = default);

    Task CompletePrintAsync(Guid jobId, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<BoardRecord>> ListRecordsAsync(
        string? kind,
        Guid? warehouseId,
        CancellationToken cancellationToken = default);

    Task<BoardRecord> AddRecordAsync(
        string kind,
        Guid? warehouseId,
        string payloadJson,
        CancellationToken cancellationToken = default);

    Task<BoardRecord> SetRecordStatusAsync(
        Guid recordId,
        string status,
        CancellationToken cancellationToken = default);
}
