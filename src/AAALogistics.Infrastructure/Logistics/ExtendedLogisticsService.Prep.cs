using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using AAALogistics.Application.Abstractions;
using AAALogistics.Application.Branding;
using AAALogistics.Application.Logistics;
using AAALogistics.Domain.Billing;
using AAALogistics.Domain.Catalog;
using AAALogistics.Domain.Documents;
using AAALogistics.Domain.Identification;
using AAALogistics.Domain.Inventory;
using AAALogistics.Domain.Operations;
using AAALogistics.Domain.Sales;
using AAALogistics.Domain.Warehouse;
using AAALogistics.Infrastructure.Documents;
using AAALogistics.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Hosting;

namespace AAALogistics.Infrastructure.Logistics;

public sealed partial class ExtendedLogisticsService
{
    public async Task<IReadOnlyCollection<OrderPrepSessionView>> JoinPrepAsync(
        JoinPrepCommand command,
        Guid userId,
        string userName,
        CancellationToken cancellationToken = default)
    {
        var ownsTransaction = _db.Database.CurrentTransaction is null;
        await using var transaction = ownsTransaction
            ? await _db.Database.BeginTransactionAsync(cancellationToken)
            : null;
        await _rlsSession.ApplyAsync(cancellationToken);

        var lockKey = $"prep:{command.SalesOrderId:N}";
        await _db.Database.ExecuteSqlInterpolatedAsync(
            $"SELECT pg_advisory_xact_lock(hashtextextended({lockKey}, 0))",
            cancellationToken);

        var order = await _db.SalesOrders.SingleOrDefaultAsync(
            value => value.Id == command.SalesOrderId,
            cancellationToken)
            ?? throw new LogisticsException(
                LogisticsErrorKind.NotFound,
                "AAA-SALES-0005",
                "El pedido de venta no existe.");
        await EnsureWarehousesInScopeAsync([order.DefaultWarehouseId], cancellationToken);

        var active = await _db.OrderPrepSessions
            .Where(value => value.SalesOrderId == command.SalesOrderId && value.IsActive)
            .ToListAsync(cancellationToken);

        if (command.Mode == PrepLockMode.Exclusive
            && active.Any(value => value.UserId != userId))
        {
            throw new LogisticsException(
                LogisticsErrorKind.Conflict,
                "AAA-PREP-0001",
                "El pedido está en preparación exclusiva por otro usuario.");
        }

        if (active.Any(value => value.Mode == PrepLockMode.Exclusive
                && value.UserId != userId))
        {
            throw new LogisticsException(
                LogisticsErrorKind.Conflict,
                "AAA-PREP-0002",
                "Hay un bloqueo exclusivo activo.");
        }

        if (!active.Any(value => value.UserId == userId))
        {
            _db.OrderPrepSessions.Add(
                new OrderPrepSession(
                    command.SalesOrderId,
                    userId,
                    userName,
                    command.Mode,
                    _clock.UtcNow));
        }

        order.StartPreparation();
        await RegeneratePrepPicksAsync(order, cancellationToken);
        await _db.SaveChangesAsync(cancellationToken);
        if (transaction is not null)
        {
            await transaction.CommitAsync(cancellationToken);
        }

        return await ListActivePrepAsync(command.SalesOrderId, cancellationToken);
    }

    public async Task LeavePrepAsync(
        Guid salesOrderId,
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        if (!await TryEnsureSalesOrderInScopeAsync(salesOrderId, cancellationToken))
        {
            return;
        }

        var sessions = await _db.OrderPrepSessions
            .Where(value =>
                value.SalesOrderId == salesOrderId
                && value.UserId == userId
                && value.IsActive)
            .ToListAsync(cancellationToken);
        foreach (var session in sessions)
        {
            session.Leave(_clock.UtcNow);
        }

        await _db.SaveChangesAsync(cancellationToken);
    }

    public async Task ForceLeavePrepAsync(
        Guid salesOrderId,
        CancellationToken cancellationToken = default)
    {
        if (!await TryEnsureSalesOrderInScopeAsync(salesOrderId, cancellationToken))
        {
            return;
        }

        var sessions = await _db.OrderPrepSessions
            .Where(value => value.SalesOrderId == salesOrderId && value.IsActive)
            .ToListAsync(cancellationToken);
        foreach (var session in sessions)
        {
            session.Leave(_clock.UtcNow);
        }

        await _db.SaveChangesAsync(cancellationToken);
    }

    public async Task MarkPreparedAsync(
        Guid salesOrderId,
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        await using var transaction =
            await _db.Database.BeginTransactionAsync(cancellationToken);
        await _rlsSession.ApplyAsync(cancellationToken);

        var order = await _db.SalesOrders.SingleOrDefaultAsync(
            value => value.Id == salesOrderId,
            cancellationToken)
            ?? throw new LogisticsException(
                LogisticsErrorKind.NotFound,
                "AAA-SALES-0005",
                "El pedido de venta no existe.");
        await EnsureWarehousesInScopeAsync([order.DefaultWarehouseId], cancellationToken);

        var sessions = await _db.OrderPrepSessions
            .Where(value => value.SalesOrderId == salesOrderId && value.IsActive)
            .ToListAsync(cancellationToken);
        if (!sessions.Any(value => value.UserId == userId))
        {
            throw new LogisticsException(
                LogisticsErrorKind.Conflict,
                "AAA-PREP-0003",
                "Debe unirse a la preparación del pedido antes de marcarlo preparado.");
        }

        var picks = await _db.PrepPickLines
            .Where(value => value.SalesOrderId == salesOrderId)
            .ToListAsync(cancellationToken);
        if (picks.Count == 0
            || picks.Any(value => value.ConfirmedUtc is null || value.ConfirmedQuantity <= 0))
        {
            throw new LogisticsException(
                LogisticsErrorKind.Conflict,
                "AAA-PREP-0006",
                "Debe confirmar todas las líneas de picking antes de marcar preparado.");
        }

        var openLines = (await _db.SalesOrderLines
                .Where(value => value.SalesOrderId == salesOrderId)
                .ToListAsync(cancellationToken))
            .Where(value => value.OpenQuantity > 0)
            .ToArray();
        foreach (var line in openLines)
        {
            var covered = picks
                .Where(value => value.SalesOrderLineId == line.Id)
                .Sum(value => value.RemainingConfirmed);
            if (covered < line.OpenQuantity)
            {
                throw new LogisticsException(
                    LogisticsErrorKind.Conflict,
                    "AAA-PREP-0007",
                    $"Picking confirmado insuficiente para la línea abierta {line.Id:D}.");
            }
        }

        order.MarkPrepared();
        foreach (var session in sessions)
        {
            session.Leave(_clock.UtcNow);
        }

        await _db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }

    public async Task<IReadOnlyCollection<OrderPrepSessionView>> ListActivePrepAsync(
        Guid salesOrderId,
        CancellationToken cancellationToken = default)
    {
        if (!await TryEnsureSalesOrderInScopeAsync(salesOrderId, cancellationToken))
        {
            return [];
        }

        var rows = await _db.OrderPrepSessions.AsNoTracking()
            .Where(value => value.SalesOrderId == salesOrderId && value.IsActive)
            .OrderBy(value => value.JoinedUtc)
            .ToListAsync(cancellationToken);
        return rows.Select(value => new OrderPrepSessionView(
            value.Id,
            value.SalesOrderId,
            value.UserId,
            value.UserName,
            value.Mode.ToString(),
            value.JoinedUtc)).ToArray();
    }

    public async Task<IReadOnlyCollection<PrepPickLineView>> ListPrepPicksAsync(
        Guid salesOrderId,
        CancellationToken cancellationToken = default)
    {
        if (!await TryEnsureSalesOrderInScopeAsync(salesOrderId, cancellationToken))
        {
            return [];
        }

        var rows = await _db.PrepPickLines.AsNoTracking()
            .Where(value => value.SalesOrderId == salesOrderId)
            .OrderBy(value => value.SalesOrderLineId)
            .ThenBy(value => value.Id)
            .ToListAsync(cancellationToken);
        return rows.Select(ToPrepPick).ToArray();
    }

    public async Task<PrepPickLineView> ConfirmPrepPickAsync(
        ConfirmPrepPickCommand command,
        CancellationToken cancellationToken = default)
    {
        if (!await TryEnsureSalesOrderInScopeAsync(command.SalesOrderId, cancellationToken))
        {
            throw new LogisticsException(
                LogisticsErrorKind.NotFound,
                "AAA-SALES-0005",
                "El pedido de venta no existe.");
        }

        var hasSession = await _db.OrderPrepSessions.AnyAsync(
            value =>
                value.SalesOrderId == command.SalesOrderId
                && value.UserId == command.UserId
                && value.IsActive,
            cancellationToken);
        if (!hasSession)
        {
            throw new LogisticsException(
                LogisticsErrorKind.Conflict,
                "AAA-PREP-0003",
                "Debe unirse a la preparación antes de confirmar picking.");
        }

        var pick = await _db.PrepPickLines.SingleOrDefaultAsync(
            value =>
                value.Id == command.PrepPickLineId
                && value.SalesOrderId == command.SalesOrderId,
            cancellationToken)
            ?? throw new LogisticsException(
                LogisticsErrorKind.NotFound,
                "AAA-PREP-0004",
                "La línea de picking no existe.");
        var order = await _db.SalesOrders.AsNoTracking()
            .SingleAsync(value => value.Id == command.SalesOrderId, cancellationToken);
        var customer = await _db.Customers.AsNoTracking()
            .SingleOrDefaultAsync(value => value.Id == order.CustomerId, cancellationToken);
        DateOnly? notBefore = customer?.MinShelfLifeDays is int days
            ? DateOnly.FromDateTime(_clock.UtcNow.UtcDateTime).AddDays(days)
            : null;
        if (pick.SuggestedLotId is Guid lotId && lotId != Guid.Empty)
        {
            var lot = await _db.Lots.AsNoTracking().SingleOrDefaultAsync(value => value.Id == lotId, cancellationToken);
            if (notBefore is DateOnly limit && (lot?.ExpiryDate is null || lot.ExpiryDate < limit))
            {
                throw new LogisticsException(
                    LogisticsErrorKind.Validation,
                    "AAA-PREP-0008",
                    "El lote no cumple la vida mínima del cliente.");
            }

            if (lot?.ExpiryDate is DateOnly expiry)
            {
            var earlier = await (
                from balance in _db.StockBalances.AsNoTracking()
                join other in _db.Lots.AsNoTracking() on balance.LotId equals other.Id
                where balance.MaterialId == pick.MaterialId
                    && balance.WarehouseId == order.DefaultWarehouseId
                    && balance.Status == StockStatus.Available
                    && balance.Quantity > 0
                    && other.ExpiryDate != null
                    && other.ExpiryDate < expiry
                    && (notBefore == null || other.ExpiryDate >= notBefore)
                select other.Id).AnyAsync(cancellationToken);
            if (earlier)
            {
                throw new LogisticsException(
                    LogisticsErrorKind.Validation,
                    "AAA-PREP-0009",
                    "Hay un lote que caduca antes y sigue siendo válido.");
            }
            }
        }

        try
        {
            pick.Confirm(command.ConfirmedQuantity, _clock.UtcNow, command.ShortReason);
        }
        catch (ArgumentOutOfRangeException exception)
        {
            throw new LogisticsException(
                LogisticsErrorKind.Validation,
                "AAA-PREP-0005",
                exception.Message);
        }

        await _db.SaveChangesAsync(cancellationToken);
        return ToPrepPick(pick);
    }

    /// <summary>
    /// false cuando el pedido no existe. Si existe y está fuera de planta, lanza AAA-SCOPE-0001.
    /// </summary>
    private async Task<bool> TryEnsureSalesOrderInScopeAsync(
        Guid salesOrderId,
        CancellationToken cancellationToken)
    {
        var ownsTransaction = _db.Database.CurrentTransaction is null;
        await using var transaction = ownsTransaction
            ? await _db.Database.BeginTransactionAsync(cancellationToken)
            : null;
        if (ownsTransaction)
        {
            await _rlsSession.ApplyAsync(cancellationToken);
        }

        var warehouseId = await _db.SalesOrders.AsNoTracking()
            .Where(value => value.Id == salesOrderId)
            .Select(value => (Guid?)value.DefaultWarehouseId)
            .SingleOrDefaultAsync(cancellationToken);
        if (warehouseId is not Guid id)
        {
            if (transaction is not null)
            {
                await transaction.CommitAsync(cancellationToken);
            }

            return false;
        }

        await EnsureWarehousesInScopeAsync([id], cancellationToken);
        if (transaction is not null)
        {
            await transaction.CommitAsync(cancellationToken);
        }

        return true;
    }

}
