using AAALogistics.Application.Logistics;
using AAALogistics.Domain.Board;
using AAALogistics.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace AAALogistics.Infrastructure.Logistics;

public sealed class OperationsBoardService(ApplicationDbContext db) : IOperationsBoard
{
    private readonly ApplicationDbContext _db = db;

    public async Task<IReadOnlyList<RegisteredDevice>> ListDevicesAsync(
        Guid? warehouseId,
        string? ownerApp,
        CancellationToken cancellationToken = default)
    {
        var query = _db.RegisteredDevices.AsNoTracking().AsQueryable();
        if (warehouseId is Guid id && id != Guid.Empty)
        {
            query = query.Where(row => row.WarehouseId == id);
        }

        if (!string.IsNullOrWhiteSpace(ownerApp))
        {
            var app = RegisteredDevice.NormalizeApp(ownerApp);
            query = query.Where(row => row.OwnerApp == app);
        }

        return await query
            .OrderBy(row => row.SortOrder)
            .ThenBy(row => row.Code)
            .ToListAsync(cancellationToken);
    }

    public async Task<RegisteredDevice> RegisterDeviceAsync(
        string code,
        string kind,
        Guid warehouseId,
        string ownerApp,
        int sortOrder,
        string? endpoint,
        Guid? assignedUserId,
        CancellationToken cancellationToken = default)
    {
        var device = new RegisteredDevice(
            code,
            kind,
            warehouseId,
            ownerApp,
            sortOrder,
            endpoint,
            DateTimeOffset.UtcNow);
        device.Assign(assignedUserId);
        _db.RegisteredDevices.Add(device);
        await _db.SaveChangesAsync(cancellationToken);
        return device;
    }

    public async Task TouchDeviceAsync(Guid deviceId, CancellationToken cancellationToken = default)
    {
        var device = await _db.RegisteredDevices.SingleOrDefaultAsync(
            row => row.Id == deviceId,
            cancellationToken) ?? throw new InvalidOperationException("Dispositivo no encontrado.");
        device.Touch(DateTimeOffset.UtcNow);
        await _db.SaveChangesAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<DeviceWorkItem>> ListWorkAsync(
        Guid deviceId,
        CancellationToken cancellationToken = default)
    {
        return await _db.DeviceWorkItems.AsNoTracking()
            .Where(row => row.DeviceId == deviceId && row.State != "done")
            .OrderBy(row => row.Position)
            .ThenBy(row => row.CreatedUtc)
            .ToListAsync(cancellationToken);
    }

    public async Task<DeviceWorkItem> EnqueueWorkAsync(
        Guid deviceId,
        string taskKind,
        string title,
        int position,
        Guid? sourceId,
        CancellationToken cancellationToken = default)
    {
        _ = await _db.RegisteredDevices.AsNoTracking()
            .SingleOrDefaultAsync(row => row.Id == deviceId, cancellationToken)
            ?? throw new InvalidOperationException("Dispositivo no encontrado.");
        var item = new DeviceWorkItem(
            deviceId,
            taskKind,
            title,
            position,
            sourceId,
            DateTimeOffset.UtcNow);
        _db.DeviceWorkItems.Add(item);
        await _db.SaveChangesAsync(cancellationToken);
        return item;
    }

    public async Task<DeviceWorkItem> AdvanceWorkAsync(
        Guid deviceId,
        Guid itemId,
        CancellationToken cancellationToken = default)
    {
        var item = await _db.DeviceWorkItems.SingleOrDefaultAsync(
            row => row.Id == itemId && row.DeviceId == deviceId,
            cancellationToken) ?? throw new InvalidOperationException("Tarea no encontrada.");
        item.Advance();
        await _db.SaveChangesAsync(cancellationToken);
        return item;
    }

    public async Task<DevicePrintJob> QueuePrintAsync(
        Guid deviceId,
        string payload,
        CancellationToken cancellationToken = default)
    {
        _ = await _db.RegisteredDevices.AsNoTracking()
            .SingleOrDefaultAsync(row => row.Id == deviceId, cancellationToken)
            ?? throw new InvalidOperationException("Dispositivo no encontrado.");
        var job = new DevicePrintJob(deviceId, payload, DateTimeOffset.UtcNow);
        _db.DevicePrintJobs.Add(job);
        await _db.SaveChangesAsync(cancellationToken);
        return job;
    }

    public async Task<IReadOnlyList<DevicePrintJob>> PendingPrintsAsync(
        string ownerApp,
        CancellationToken cancellationToken = default)
    {
        var app = RegisteredDevice.NormalizeApp(ownerApp);
        var deviceIds = _db.RegisteredDevices.AsNoTracking()
            .Where(row => row.OwnerApp == app && row.Kind == "printer")
            .Select(row => row.Id);
        return await _db.DevicePrintJobs.AsNoTracking()
            .Where(row => row.State == "pending" && deviceIds.Contains(row.DeviceId))
            .OrderBy(row => row.CreatedUtc)
            .ToListAsync(cancellationToken);
    }

    public async Task CompletePrintAsync(Guid jobId, CancellationToken cancellationToken = default)
    {
        var job = await _db.DevicePrintJobs.SingleOrDefaultAsync(
            row => row.Id == jobId,
            cancellationToken) ?? throw new InvalidOperationException("Trabajo de impresión no encontrado.");
        job.Complete();
        await _db.SaveChangesAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<BoardRecord>> ListRecordsAsync(
        string? kind,
        Guid? warehouseId,
        CancellationToken cancellationToken = default)
    {
        var query = _db.BoardRecords.AsNoTracking().AsQueryable();
        if (!string.IsNullOrWhiteSpace(kind))
        {
            var normalized = kind.Trim().ToLowerInvariant();
            query = query.Where(row => row.Kind == normalized);
        }

        if (warehouseId is Guid id && id != Guid.Empty)
        {
            query = query.Where(row => row.WarehouseId == id);
        }

        return await query
            .OrderByDescending(row => row.CreatedUtc)
            .Take(500)
            .ToListAsync(cancellationToken);
    }

    public async Task<BoardRecord> AddRecordAsync(
        string kind,
        Guid? warehouseId,
        string payloadJson,
        CancellationToken cancellationToken = default)
    {
        var normalized = (kind ?? string.Empty).Trim().ToLowerInvariant();
        var alreadyIssued = false;
        if (normalized == "sscc-issue")
        {
            using var peek = System.Text.Json.JsonDocument.Parse(
                string.IsNullOrWhiteSpace(payloadJson) ? "{}" : payloadJson);
            if (peek.RootElement.TryGetProperty("sscc", out var ssccNode)
                && ssccNode.ValueKind == System.Text.Json.JsonValueKind.String)
            {
                alreadyIssued = await SsccUsedWithinYear(
                    ssccNode.GetString() ?? string.Empty,
                    cancellationToken);
            }
        }

        var json = BoardRules.Validate(normalized, payloadJson, _ => alreadyIssued);
        var record = new BoardRecord(normalized, warehouseId, json, DateTimeOffset.UtcNow);
        _db.BoardRecords.Add(record);
        await _db.SaveChangesAsync(cancellationToken);
        return record;
    }

    public async Task<BoardRecord> SetRecordStatusAsync(
        Guid recordId,
        string status,
        CancellationToken cancellationToken = default)
    {
        var record = await _db.BoardRecords.SingleOrDefaultAsync(
            row => row.Id == recordId,
            cancellationToken) ?? throw new InvalidOperationException("Registro no encontrado.");
        record.SetStatus(status);
        await _db.SaveChangesAsync(cancellationToken);
        return record;
    }

    private async Task<bool> SsccUsedWithinYear(string sscc, CancellationToken cancellationToken)
    {
        var since = DateTimeOffset.UtcNow.AddYears(-1);
        var rows = await _db.BoardRecords.AsNoTracking()
            .Where(row => row.Kind == "sscc-issue" && row.CreatedUtc >= since)
            .Select(row => row.PayloadJson)
            .ToListAsync(cancellationToken);
        return rows.Any(payload => payload.Contains(sscc, StringComparison.Ordinal));
    }
}
