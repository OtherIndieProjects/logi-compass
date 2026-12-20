using AAALogistics.Domain.Common;

namespace AAALogistics.Domain.Board;

public sealed class RegisteredDevice : Entity
{
    private RegisteredDevice()
    {
    }

    public RegisteredDevice(
        string code,
        string kind,
        Guid warehouseId,
        string ownerApp,
        int sortOrder,
        string? endpoint,
        DateTimeOffset createdUtc)
    {
        Code = Required(code, 40);
        Kind = Required(kind, 40);
        if (warehouseId == Guid.Empty)
        {
            throw new ArgumentException("El almacén es obligatorio.", nameof(warehouseId));
        }

        WarehouseId = warehouseId;
        OwnerApp = NormalizeApp(ownerApp);
        SortOrder = sortOrder;
        Endpoint = string.IsNullOrWhiteSpace(endpoint) ? null : endpoint.Trim();
        Status = "active";
        CreatedUtc = createdUtc;
    }

    public string Code { get; private set; } = string.Empty;

    public string Kind { get; private set; } = string.Empty;

    public Guid WarehouseId { get; private set; }

    public string OwnerApp { get; private set; } = string.Empty;

    public Guid? AssignedUserId { get; private set; }

    public string Status { get; private set; } = "active";

    public int SortOrder { get; private set; }

    public string? Endpoint { get; private set; }

    public DateTimeOffset CreatedUtc { get; private set; }

    public DateTimeOffset? LastSeenUtc { get; private set; }

    public void Assign(Guid? userId) => AssignedUserId = userId is Guid id && id != Guid.Empty ? id : null;

    public void Touch(DateTimeOffset utc) => LastSeenUtc = utc;

    public void Retire() => Status = "retired";

    public static string NormalizeApp(string ownerApp)
    {
        var text = (ownerApp ?? string.Empty).Trim().ToLowerInvariant();
        if (text is not ("productos" or "vehiculos"))
        {
            throw new ArgumentException(
                "El puesto pertenece a productos o a vehiculos.",
                nameof(ownerApp));
        }

        return text;
    }

    private static string Required(string value, int max)
    {
        var text = (value ?? string.Empty).Trim();
        if (text.Length == 0 || text.Length > max)
        {
            throw new ArgumentException("Valor obligatorio.", nameof(value));
        }

        return text;
    }
}

public sealed class DeviceWorkItem : Entity
{
    private DeviceWorkItem()
    {
    }

    public DeviceWorkItem(
        Guid deviceId,
        string taskKind,
        string title,
        int position,
        Guid? sourceId,
        DateTimeOffset createdUtc)
    {
        if (deviceId == Guid.Empty)
        {
            throw new ArgumentException("El dispositivo es obligatorio.", nameof(deviceId));
        }

        DeviceId = deviceId;
        TaskKind = (taskKind ?? string.Empty).Trim().ToLowerInvariant();
        if (TaskKind is not ("receipt" or "putaway" or "pick" or "count"))
        {
            throw new ArgumentException(
                "La tarea es receipt, putaway, pick o count.",
                nameof(taskKind));
        }

        Title = (title ?? string.Empty).Trim();
        if (Title.Length is 0 or > 200)
        {
            throw new ArgumentException("El título de la tarea es obligatorio.", nameof(title));
        }

        Position = position;
        SourceId = sourceId is Guid id && id != Guid.Empty ? id : null;
        State = "queued";
        CreatedUtc = createdUtc;
    }

    public Guid DeviceId { get; private set; }

    public string TaskKind { get; private set; } = string.Empty;

    public string Title { get; private set; } = string.Empty;

    public int Position { get; private set; }

    public Guid? SourceId { get; private set; }

    public string State { get; private set; } = "queued";

    public DateTimeOffset CreatedUtc { get; private set; }

    public void Advance()
    {
        State = State switch
        {
            "queued" => "active",
            "active" => "done",
            _ => State,
        };
    }
}

public sealed class DevicePrintJob : Entity
{
    private DevicePrintJob()
    {
    }

    public DevicePrintJob(Guid deviceId, string payload, DateTimeOffset createdUtc)
    {
        if (deviceId == Guid.Empty)
        {
            throw new ArgumentException("El dispositivo es obligatorio.", nameof(deviceId));
        }

        Payload = (payload ?? string.Empty).Trim();
        if (Payload.Length is 0 or > 8000)
        {
            throw new ArgumentException("El trabajo de impresión está vacío.", nameof(payload));
        }

        DeviceId = deviceId;
        State = "pending";
        CreatedUtc = createdUtc;
    }

    public Guid DeviceId { get; private set; }

    public string Payload { get; private set; } = string.Empty;

    public string State { get; private set; } = "pending";

    public DateTimeOffset CreatedUtc { get; private set; }

    public void Complete() => State = "done";
}

public sealed class BoardRecord : Entity
{
    private BoardRecord()
    {
    }

    public BoardRecord(
        string kind,
        Guid? warehouseId,
        string payloadJson,
        DateTimeOffset createdUtc)
    {
        Kind = (kind ?? string.Empty).Trim().ToLowerInvariant();
        WarehouseId = warehouseId is Guid id && id != Guid.Empty ? id : null;
        PayloadJson = payloadJson;
        Status = "open";
        CreatedUtc = createdUtc;
    }

    public string Kind { get; private set; } = string.Empty;

    public Guid? WarehouseId { get; private set; }

    public string PayloadJson { get; private set; } = "{}";

    public string Status { get; private set; } = "open";

    public DateTimeOffset CreatedUtc { get; private set; }

    public void SetStatus(string status)
    {
        var text = (status ?? string.Empty).Trim().ToLowerInvariant();
        if (text is not ("open" or "done" or "cancelled" or "blocked"))
        {
            throw new ArgumentException("Estado no válido.", nameof(status));
        }

        Status = text;
    }
}
