using AAALogistics.Domain.Board;
using Microsoft.EntityFrameworkCore;

namespace AAALogistics.Infrastructure.Persistence;

public sealed partial class ApplicationDbContext
{
    public DbSet<RegisteredDevice> RegisteredDevices => Set<RegisteredDevice>();

    public DbSet<DeviceWorkItem> DeviceWorkItems => Set<DeviceWorkItem>();

    public DbSet<DevicePrintJob> DevicePrintJobs => Set<DevicePrintJob>();

    public DbSet<BoardRecord> BoardRecords => Set<BoardRecord>();

    private static void ConfigureBoard(ModelBuilder builder)
    {
        builder.Entity<RegisteredDevice>(entity =>
        {
            entity.ToTable("registered_devices");
            entity.HasKey(row => row.Id);
            entity.Property(row => row.Code).HasMaxLength(40).IsRequired();
            entity.Property(row => row.Kind).HasMaxLength(40).IsRequired();
            entity.Property(row => row.OwnerApp).HasMaxLength(20).IsRequired();
            entity.Property(row => row.Status).HasMaxLength(20).IsRequired();
            entity.Property(row => row.Endpoint).HasMaxLength(200);
            entity.HasIndex(row => new { row.WarehouseId, row.Code }).IsUnique();
        });

        builder.Entity<DeviceWorkItem>(entity =>
        {
            entity.ToTable("device_work_items");
            entity.HasKey(row => row.Id);
            entity.Property(row => row.TaskKind).HasMaxLength(20).IsRequired();
            entity.Property(row => row.Title).HasMaxLength(200).IsRequired();
            entity.Property(row => row.State).HasMaxLength(20).IsRequired();
            entity.HasIndex(row => new { row.DeviceId, row.Position });
        });

        builder.Entity<DevicePrintJob>(entity =>
        {
            entity.ToTable("device_print_jobs");
            entity.HasKey(row => row.Id);
            entity.Property(row => row.Payload).HasMaxLength(8000).IsRequired();
            entity.Property(row => row.State).HasMaxLength(20).IsRequired();
            entity.HasIndex(row => row.State);
        });

        builder.Entity<BoardRecord>(entity =>
        {
            entity.ToTable("board_records");
            entity.HasKey(row => row.Id);
            entity.Property(row => row.Kind).HasMaxLength(40).IsRequired();
            entity.Property(row => row.PayloadJson).HasColumnType("jsonb").IsRequired();
            entity.Property(row => row.Status).HasMaxLength(20).IsRequired();
            entity.HasIndex(row => new { row.Kind, row.CreatedUtc });
        });
    }
}
