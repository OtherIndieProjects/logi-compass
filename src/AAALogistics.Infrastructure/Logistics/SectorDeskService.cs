using AAALogistics.Application.Abstractions;
using AAALogistics.Application.Logistics;
using AAALogistics.Domain.Handling;
using AAALogistics.Domain.Inventory;
using AAALogistics.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace AAALogistics.Infrastructure.Logistics;

public sealed class SectorDeskService(ApplicationDbContext db, IClock clock) : ISectorDesk
{
    public Task<MaterialHandling?> GetMaterialAsync(Guid materialId, CancellationToken cancellationToken = default) =>
        db.MaterialHandlings.AsNoTracking().SingleOrDefaultAsync(row => row.MaterialId == materialId, cancellationToken);

    public async Task<MaterialHandling> SaveMaterialAsync(MaterialHandling profile, CancellationToken cancellationToken = default)
    {
        var existing = await db.MaterialHandlings.SingleOrDefaultAsync(row => row.MaterialId == profile.MaterialId, cancellationToken);
        if (existing is null)
        {
            db.MaterialHandlings.Add(profile);
        }
        else
        {
            db.Entry(existing).CurrentValues.SetValues(profile);
        }

        await db.SaveChangesAsync(cancellationToken);
        return existing ?? profile;
    }

    public Task<LocationHandling?> GetLocationAsync(Guid locationId, CancellationToken cancellationToken = default) =>
        db.LocationHandlings.AsNoTracking().SingleOrDefaultAsync(row => row.LocationId == locationId, cancellationToken);

    public async Task<LocationHandling> SaveLocationAsync(LocationHandling profile, CancellationToken cancellationToken = default)
    {
        var existing = await db.LocationHandlings.SingleOrDefaultAsync(row => row.LocationId == profile.LocationId, cancellationToken);
        if (existing is null)
        {
            db.LocationHandlings.Add(profile);
        }
        else
        {
            db.Entry(existing).CurrentValues.SetValues(profile);
        }

        await db.SaveChangesAsync(cancellationToken);
        return existing ?? profile;
    }

    public async Task SetShelfLifeAsync(Guid customerId, int? days, CancellationToken cancellationToken = default)
    {
        var customer = await db.Customers.SingleOrDefaultAsync(row => row.Id == customerId, cancellationToken)
            ?? throw new LogisticsException(LogisticsErrorKind.NotFound, "AAA-SECTOR-0001", "El cliente no existe.");
        customer.SetMinShelfLife(days);
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task<SensorWatch> BindSensorAsync(
        Guid deviceId,
        Guid locationId,
        int silentAfterMinutes,
        DateTimeOffset? calibratedUtc,
        CancellationToken cancellationToken = default)
    {
        var watch = await db.SensorWatches.SingleOrDefaultAsync(
            row => row.DeviceId == deviceId && row.LocationId == locationId,
            cancellationToken);
        if (watch is null)
        {
            watch = new SensorWatch(deviceId, locationId, silentAfterMinutes, clock.UtcNow);
            db.SensorWatches.Add(watch);
        }

        if (calibratedUtc is DateTimeOffset calibrated)
        {
            watch.Calibrate(calibrated);
        }

        await db.SaveChangesAsync(cancellationToken);
        return watch;
    }

    public async Task<ColdReading> AddReadingAsync(
        Guid sensorId,
        decimal celsius,
        decimal? humidity,
        DateTimeOffset? observedUtc,
        CancellationToken cancellationToken = default)
    {
        var sensor = await db.SensorWatches.SingleOrDefaultAsync(row => row.Id == sensorId, cancellationToken)
            ?? throw new LogisticsException(LogisticsErrorKind.NotFound, "AAA-COLD-0001", "La sonda no existe.");
        var when = observedUtc ?? clock.UtcNow;
        var reading = new ColdReading(sensor.Id, celsius, humidity, when);
        db.ColdReadings.Add(reading);
        sensor.Touch(when);

        var place = await db.LocationHandlings.AsNoTracking()
            .SingleOrDefaultAsync(row => row.LocationId == sensor.LocationId, cancellationToken);
        var outOfBand = place?.OutOfBand(celsius) == true;
        if (!outOfBand && humidity is decimal moist)
        {
            var materials = await MaterialsAtAsync(sensor.LocationId, cancellationToken);
            outOfBand = materials.Any(row =>
                (row.MinHumidity is decimal min && moist < min)
                || (row.MaxHumidity is decimal max && moist > max)
                || (row.MinCelsius is decimal low && celsius < low)
                || (row.MaxCelsius is decimal high && celsius > high));
        }

        if (outOfBand)
        {
            var open = await db.ColdExcursions.SingleOrDefaultAsync(
                row => row.SensorId == sensor.Id && row.Status == "open",
                cancellationToken);
            if (open is null)
            {
                open = new ColdExcursion(sensor.Id, sensor.LocationId, celsius, when);
                db.ColdExcursions.Add(open);
            }
            else
            {
                open.Observe(celsius);
            }

            var materials = await MaterialsAtAsync(sensor.LocationId, cancellationToken);
            var limit = materials.Select(row => row.MaxMinutesOut).Where(row => row is not null).Select(row => row!.Value).DefaultIfEmpty(0).Min();
            if (open.Minutes(when) >= limit)
            {
                await HoldLocationAsync(sensor.LocationId, cancellationToken);
            }
        }

        await db.SaveChangesAsync(cancellationToken);
        return reading;
    }

    public async Task<IReadOnlyList<SensorWatch>> SilentSensorsAsync(CancellationToken cancellationToken = default)
    {
        var rows = await db.SensorWatches.AsNoTracking().ToListAsync(cancellationToken);
        return rows.Where(row => row.IsSilent(clock.UtcNow)).ToArray();
    }

    public async Task<IReadOnlyList<ColdExcursion>> ListExcursionsAsync(bool openOnly, CancellationToken cancellationToken = default)
    {
        var query = db.ColdExcursions.AsNoTracking().AsQueryable();
        if (openOnly)
        {
            query = query.Where(row => row.Status == "open");
        }

        return await query.OrderByDescending(row => row.StartedUtc).ToListAsync(cancellationToken);
    }

    public async Task<ColdExcursion> CloseExcursionAsync(Guid excursionId, string disposition, CancellationToken cancellationToken = default)
    {
        var row = await db.ColdExcursions.SingleOrDefaultAsync(value => value.Id == excursionId, cancellationToken)
            ?? throw new LogisticsException(LogisticsErrorKind.NotFound, "AAA-COLD-0002", "La excursión no existe.");
        row.Close(disposition, clock.UtcNow);
        var status = disposition switch
        {
            "release" => StockStatus.Available,
            "damage" => StockStatus.Damaged,
            _ => StockStatus.Blocked,
        };
        var balances = await db.StockBalances.Where(value => value.LocationId == row.LocationId && value.Quantity > 0).ToListAsync(cancellationToken);
        foreach (var balance in balances)
        {
            balance.SetStatus(status);
        }

        await db.SaveChangesAsync(cancellationToken);
        return row;
    }

    public async Task<IReadOnlyList<AffectedStock>> AffectedAsync(Guid excursionId, CancellationToken cancellationToken = default)
    {
        var row = await db.ColdExcursions.AsNoTracking().SingleOrDefaultAsync(value => value.Id == excursionId, cancellationToken)
            ?? throw new LogisticsException(LogisticsErrorKind.NotFound, "AAA-COLD-0002", "La excursión no existe.");
        var end = row.EndedUtc ?? clock.UtcNow;
        var here = await db.StockBalances.AsNoTracking()
            .Where(value => value.LocationId == row.LocationId && value.Quantity > 0)
            .Select(value => new AffectedStock(value.MaterialId, value.LotId, "stock", null))
            .ToListAsync(cancellationToken);
        var left = await db.StockMovements.AsNoTracking()
            .Where(value =>
                value.LocationId == row.LocationId
                && value.PostedUtc >= row.StartedUtc
                && value.PostedUtc <= end
                && (value.Type == StockMovementType.Delivery || value.Type == StockMovementType.TransferOut))
            .Select(value => new AffectedStock(value.MaterialId, value.LotId, value.Type.ToString(), value.OriginDocumentId))
            .ToListAsync(cancellationToken);
        return here.Concat(left).ToArray();
    }

    public async Task<ItemSerial> SetSerialAsync(
        Guid materialId,
        Guid? lotId,
        string code,
        string status,
        CancellationToken cancellationToken = default)
    {
        var serial = await db.ItemSerials.SingleOrDefaultAsync(
            row => row.MaterialId == materialId && row.Code == code,
            cancellationToken);
        if (serial is null)
        {
            serial = new ItemSerial(materialId, lotId, code, clock.UtcNow);
            db.ItemSerials.Add(serial);
        }

        serial.SetStatus(status == "emvo" ? "pending-emvo" : status);
        await db.SaveChangesAsync(cancellationToken);
        return serial;
    }

    public async Task<IReadOnlyList<MaterialHandling>> DeliveryAdrAsync(Guid deliveryId, CancellationToken cancellationToken = default)
    {
        var materialIds = await db.DeliveryLines.AsNoTracking()
            .Where(row => row.DeliveryId == deliveryId)
            .Select(row => row.MaterialId)
            .Distinct()
            .ToListAsync(cancellationToken);
        return await db.MaterialHandlings.AsNoTracking()
            .Where(row => materialIds.Contains(row.MaterialId) && row.UnNumber != null)
            .ToListAsync(cancellationToken);
    }

    private async Task<List<MaterialHandling>> MaterialsAtAsync(Guid locationId, CancellationToken cancellationToken)
    {
        var ids = await db.StockBalances.AsNoTracking()
            .Where(row => row.LocationId == locationId && row.Quantity > 0)
            .Select(row => row.MaterialId)
            .Distinct()
            .ToListAsync(cancellationToken);
        return await db.MaterialHandlings.AsNoTracking()
            .Where(row => ids.Contains(row.MaterialId))
            .ToListAsync(cancellationToken);
    }

    private async Task HoldLocationAsync(Guid locationId, CancellationToken cancellationToken)
    {
        var balances = await db.StockBalances.Where(row => row.LocationId == locationId && row.Quantity > 0).ToListAsync(cancellationToken);
        foreach (var balance in balances)
        {
            if (balance.Status == StockStatus.Available)
            {
                balance.SetStatus(StockStatus.Quality);
            }
        }
    }
}
