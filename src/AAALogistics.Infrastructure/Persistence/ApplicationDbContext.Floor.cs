using AAALogistics.Domain.Floor;
using Microsoft.EntityFrameworkCore;

namespace AAALogistics.Infrastructure.Persistence;

public sealed partial class ApplicationDbContext
{
    public DbSet<FloorPresence> FloorPresences => Set<FloorPresence>();

    public DbSet<ProductionConfirmation> ProductionConfirmations => Set<ProductionConfirmation>();

    public DbSet<InspectionResult> InspectionResults => Set<InspectionResult>();

    public DbSet<InboundArrival> InboundArrivals => Set<InboundArrival>();

    public DbSet<FloorAttribute> FloorAttributes => Set<FloorAttribute>();

    private static void ConfigureFloor(ModelBuilder builder)
    {
        builder.Entity<FloorPresence>(entity =>
        {
            entity.ToTable("floor_presence");
            entity.HasKey(value => value.Id);
            entity.Property(value => value.Department).HasMaxLength(20);
            entity.Property(value => value.ClientApp).HasMaxLength(40);
            entity.HasIndex(value => value.UserId).IsUnique();
        });

        builder.Entity<ProductionConfirmation>(entity =>
        {
            entity.ToTable("production_confirmations");
            entity.HasKey(value => value.Id);
            entity.Property(value => value.LotCode).HasMaxLength(40);
            entity.Property(value => value.ComponentLotCode).HasMaxLength(40);
            entity.Property(value => value.GoodQuantity).HasPrecision(18, 6);
            entity.Property(value => value.ScrapQuantity).HasPrecision(18, 6);
            entity.HasIndex(value => value.ProductionOrderId);
        });

        builder.Entity<InspectionResult>(entity =>
        {
            entity.ToTable("inspection_results");
            entity.HasKey(value => value.Id);
            entity.Property(value => value.Note).HasMaxLength(400);
            entity.HasIndex(value => value.CharacteristicId);
        });

        builder.Entity<InboundArrival>(entity =>
        {
            entity.ToTable("inbound_arrivals");
            entity.HasKey(value => value.Id);
            entity.Property(value => value.Note).HasMaxLength(400);
            entity.Property(value => value.Status).HasMaxLength(20);
            entity.HasIndex(value => value.WarehouseId);
        });

        builder.Entity<FloorAttribute>(entity =>
        {
            entity.ToTable("floor_attributes");
            entity.HasKey(value => value.Id);
            entity.Property(value => value.DocumentType).HasMaxLength(40);
            entity.Property(value => value.Code).HasMaxLength(40);
            entity.Property(value => value.Value).HasMaxLength(500);
            entity.HasIndex(value => new { value.DocumentType, value.DocumentId, value.Code });
        });
    }
}
