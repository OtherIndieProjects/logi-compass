using AAALogistics.Domain.Common;

namespace AAALogistics.Application.Logistics;

public sealed record MasterLifecycleView(
    string Kind,
    Guid Id,
    string LifecycleStatus,
    string LifecycleLabel,
    bool Exists);

public interface IMasterLifecycleLookup
{
    Task<MasterLifecycleView> ResolveWarehouseAsync(
        Guid warehouseId,
        CancellationToken cancellationToken = default);

    Task<MasterLifecycleView> ResolveLocationAsync(
        Guid locationId,
        CancellationToken cancellationToken = default);
}
