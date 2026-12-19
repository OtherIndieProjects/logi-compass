using AAALogistics.Domain.Handling;
using Microsoft.EntityFrameworkCore;

namespace AAALogistics.Infrastructure.Persistence;

public sealed partial class ApplicationDbContext
{
    public DbSet<MaterialHandling> MaterialHandlings => Set<MaterialHandling>();

    public DbSet<LocationHandling> LocationHandlings => Set<LocationHandling>();

    public DbSet<SensorWatch> SensorWatches => Set<SensorWatch>();

    public DbSet<ColdReading> ColdReadings => Set<ColdReading>();

    public DbSet<ColdExcursion> ColdExcursions => Set<ColdExcursion>();

    public DbSet<ItemSerial> ItemSerials => Set<ItemSerial>();

    private static void ConfigureHandling(ModelBuilder builder)
    {
        builder.Entity<MaterialHandling>(entity =>
        {
            entity.ToTable("material_handlings");
            entity.HasKey(row => row.Id);
            entity.Property(row => row.TempClass).HasMaxLength(20);
            entity.Property(row => row.AllergenList).HasMaxLength(200);
            entity.Property(row => row.UnNumber).HasMaxLength(4);
            entity.Property(row => row.ShippingName).HasMaxLength(200);
            entity.Property(row => row.TechnicalName).HasMaxLength(200);
            entity.Property(row => row.StorageClass).HasMaxLength(8);
            entity.HasIndex(row => row.MaterialId).IsUnique();
        });

        builder.Entity<LocationHandling>(entity =>
        {
            entity.ToTable("location_handlings");
            entity.HasKey(row => row.Id);
            entity.Property(row => row.TempClass).HasMaxLength(20);
            entity.Property(row => row.StorageClass).HasMaxLength(8);
            entity.Property(row => row.AllowedConditions).HasMaxLength(40);
            entity.HasIndex(row => row.LocationId).IsUnique();
        });

        builder.Entity<SensorWatch>(entity =>
        {
            entity.ToTable("sensor_watches");
            entity.HasKey(row => row.Id);
            entity.HasIndex(row => new { row.DeviceId, row.LocationId }).IsUnique();
        });

        builder.Entity<ColdReading>(entity =>
        {
            entity.ToTable("cold_readings");
            entity.HasKey(row => row.Id);
            entity.Property(row => row.Celsius).HasPrecision(8, 2);
            entity.Property(row => row.Humidity).HasPrecision(8, 2);
            entity.HasIndex(row => row.ObservedUtc);
        });

        builder.Entity<ColdExcursion>(entity =>
        {
            entity.ToTable("cold_excursions");
            entity.HasKey(row => row.Id);
            entity.Property(row => row.Status).HasMaxLength(20);
            entity.Property(row => row.Disposition).HasMaxLength(20);
            entity.HasIndex(row => row.Status);
        });

        builder.Entity<ItemSerial>(entity =>
        {
            entity.ToTable("item_serials");
            entity.HasKey(row => row.Id);
            entity.Property(row => row.Code).HasMaxLength(40);
            entity.Property(row => row.Status).HasMaxLength(20);
            entity.HasIndex(row => new { row.MaterialId, row.Code }).IsUnique();
        });
    }
}
