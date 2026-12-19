using AAALogistics.Application.Logistics;
using AAALogistics.Domain.Common;
using AAALogistics.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace AAALogistics.Infrastructure.Logistics;

public sealed class MasterLifecycleLookup(ApplicationDbContext db) : IMasterLifecycleLookup
{
    public async Task<MasterLifecycleView> ResolveWarehouseAsync(
        Guid warehouseId,
        CancellationToken cancellationToken = default)
    {
        var row = await db.Warehouses.AsNoTracking()
            .SingleOrDefaultAsync(value => value.Id == warehouseId, cancellationToken);
        if (row is null)
        {
            return Missing("warehouse", warehouseId);
        }

        return ToView("warehouse", row.Id, row.LifecycleStatus);
    }

    public async Task<MasterLifecycleView> ResolveLocationAsync(
        Guid locationId,
        CancellationToken cancellationToken = default)
    {
        var row = await db.LocationNodes.AsNoTracking()
            .SingleOrDefaultAsync(value => value.Id == locationId, cancellationToken);
        if (row is null)
        {
            return Missing("location", locationId);
        }

        return ToView("location", row.Id, row.LifecycleStatus);
    }

    private static MasterLifecycleView Missing(string kind, Guid id) =>
        new(
            kind,
            id,
            MasterLifecycleStatus.Missing.ToString(),
            MasterLifecycle.ToAuditLabel(MasterLifecycleStatus.Missing),
            Exists: false);

    private static MasterLifecycleView ToView(
        string kind,
        Guid id,
        MasterLifecycleStatus status) =>
        new(
            kind,
            id,
            status.ToString(),
            MasterLifecycle.ToAuditLabel(status),
            Exists: true);
}
