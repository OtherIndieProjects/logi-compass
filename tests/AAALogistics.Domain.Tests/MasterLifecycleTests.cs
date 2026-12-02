using AAALogistics.Domain.Common;
using AAALogistics.Domain.Warehouse;
using CatalogWarehouse = AAALogistics.Domain.Catalog.Warehouse;

namespace AAALogistics.Domain.Tests;

public sealed class MasterLifecycleTests
{
    [Fact]
    public void FromFlags_maps_active_deactivated_deleted()
    {
        Assert.Equal(MasterLifecycleStatus.Active, MasterLifecycle.FromFlags(true, null));
        Assert.Equal(MasterLifecycleStatus.Deactivated, MasterLifecycle.FromFlags(false, null));
        Assert.Equal(
            MasterLifecycleStatus.Deleted,
            MasterLifecycle.FromFlags(false, DateTimeOffset.UtcNow));
        Assert.Equal(
            MasterLifecycleStatus.Deleted,
            MasterLifecycle.FromFlags(true, DateTimeOffset.UtcNow));
    }

    [Fact]
    public void Warehouse_deactivate_reactivate_and_tombstone()
    {
        var warehouse = new CatalogWarehouse("WH1", "Almacén 1");
        Assert.Equal(MasterLifecycleStatus.Active, warehouse.LifecycleStatus);

        warehouse.Deactivate();
        Assert.Equal(MasterLifecycleStatus.Deactivated, warehouse.LifecycleStatus);

        warehouse.Activate();
        Assert.Equal(MasterLifecycleStatus.Active, warehouse.LifecycleStatus);

        warehouse.MarkDeleted();
        Assert.Equal(MasterLifecycleStatus.Deleted, warehouse.LifecycleStatus);
        Assert.Throws<InvalidOperationException>(() => warehouse.Activate());
    }

    [Fact]
    public void Location_tombstone_blocks_reactivate()
    {
        var location = new LocationNode(Guid.CreateVersion7(), "Z1", "Zona", LocationNodeKind.Zone);
        location.MarkDeleted();
        Assert.Equal(MasterLifecycleStatus.Deleted, location.LifecycleStatus);
        Assert.Throws<InvalidOperationException>(() => location.Activate());
    }

    [Theory]
    [InlineData(MasterLifecycleStatus.Active, "activo")]
    [InlineData(MasterLifecycleStatus.Deactivated, "desactivado")]
    [InlineData(MasterLifecycleStatus.Deleted, "eliminado")]
    [InlineData(MasterLifecycleStatus.Missing, "no_existe")]
    public void Audit_labels_are_spanish(MasterLifecycleStatus status, string expected) =>
        Assert.Equal(expected, MasterLifecycle.ToAuditLabel(status));
}
