namespace AAALogistics.Domain.Common;

/// <summary>
/// Ciclo de vida de maestros para operación y anti-fraude.
/// <see cref="Missing"/> solo en informes cuando el Id no está en BD.
/// </summary>
public enum MasterLifecycleStatus
{
    Active = 0,
    Deactivated = 1,
    Deleted = 2,
    Missing = 3,
}

public static class MasterLifecycle
{
    public static MasterLifecycleStatus FromFlags(bool isActive, DateTimeOffset? deletedAtUtc) =>
        deletedAtUtc is not null
            ? MasterLifecycleStatus.Deleted
            : isActive
                ? MasterLifecycleStatus.Active
                : MasterLifecycleStatus.Deactivated;

    public static string ToAuditLabel(MasterLifecycleStatus status) => status switch
    {
        MasterLifecycleStatus.Active => "activo",
        MasterLifecycleStatus.Deactivated => "desactivado",
        MasterLifecycleStatus.Deleted => "eliminado",
        MasterLifecycleStatus.Missing => "no_existe",
        _ => status.ToString().ToLowerInvariant(),
    };
}
