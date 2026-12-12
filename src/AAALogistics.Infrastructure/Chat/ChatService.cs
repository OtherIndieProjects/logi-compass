using AAALogistics.Application.Chat;
using AAALogistics.Application.Logistics;
using AAALogistics.Domain.Chat;
using AAALogistics.Domain.Security;
using AAALogistics.Infrastructure.Identity;
using AAALogistics.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace AAALogistics.Infrastructure.Chat;

public sealed class ChatService(
    ApplicationDbContext dbContext,
    IRequestContext requestContext,
    UserManager<ApplicationUser> userManager,
    IChatRealtime? chatRealtime = null) : IChatService
{
    public const string GlobalCode = "global";
    public const string DeptProductosCode = "dept:productos";
    public const string DeptVehiculosCode = "dept:vehiculos";
    /// <summary>Canal departamento para apps tipo Ventas (seed anticipado).</summary>
    public const string DeptVentasCode = "dept:ventas";

    private readonly ApplicationDbContext _db =
        dbContext ?? throw new ArgumentNullException(nameof(dbContext));
    private readonly IRequestContext _request =
        requestContext ?? throw new ArgumentNullException(nameof(requestContext));
    private readonly UserManager<ApplicationUser> _users =
        userManager ?? throw new ArgumentNullException(nameof(userManager));
    private readonly IChatRealtime _realtime = chatRealtime ?? new NoOpChatRealtime();

    public async Task EnsureSystemChannelsAsync(CancellationToken cancellationToken = default)
    {
        await EnsureChannelAsync(
            ChatChannelKind.Global,
            GlobalCode,
            "Chat global",
            cancellationToken);
        await EnsureChannelAsync(
            ChatChannelKind.Department,
            DeptProductosCode,
            "Departamento · Productos",
            cancellationToken);
        await EnsureChannelAsync(
            ChatChannelKind.Department,
            DeptVehiculosCode,
            "Departamento · Vehículos",
            cancellationToken);
        await EnsureChannelAsync(
            ChatChannelKind.Department,
            DeptVentasCode,
            "Departamento · Ventas",
            cancellationToken);
    }

    public async Task<IReadOnlyList<ChatChannelView>> ListChannelsAsync(
        CancellationToken cancellationToken = default)
    {
        var userId = RequireUserId();
        await EnsureSystemChannelsAsync(cancellationToken);

        var channels = await _db.ChatChannels
            .AsNoTracking()
            .OrderBy(c => c.Kind)
            .ThenBy(c => c.Code)
            .ToListAsync(cancellationToken);

        var memberChannelIds = await _db.ChatChannelMembers
            .AsNoTracking()
            .Where(m => m.UserId == userId)
            .Select(m => m.ChannelId)
            .ToListAsync(cancellationToken);
        var memberSet = memberChannelIds.ToHashSet();

        var visible = channels
            .Where(c =>
                c.Kind is ChatChannelKind.Global or ChatChannelKind.Department
                || memberSet.Contains(c.Id))
            .ToList();

        var channelIds = visible.Select(c => c.Id).ToList();
        var lastByChannel = await _db.ChatMessages
            .AsNoTracking()
            .Where(m => channelIds.Contains(m.ChannelId))
            .GroupBy(m => m.ChannelId)
            .Select(g => new { ChannelId = g.Key, LastUtc = g.Max(x => x.CreatedUtc) })
            .ToDictionaryAsync(x => x.ChannelId, x => (DateTimeOffset?)x.LastUtc, cancellationToken);

        var reads = await _db.ChatChannelReadStates
            .AsNoTracking()
            .Where(r => r.UserId == userId && channelIds.Contains(r.ChannelId))
            .ToDictionaryAsync(r => r.ChannelId, r => r.LastReadUtc, cancellationToken);

        var unreadCounts = new Dictionary<Guid, int>();
        foreach (var channel in visible)
        {
            var readUtc = reads.TryGetValue(channel.Id, out var marked)
                ? marked
                : DateTimeOffset.MinValue;
            var unread = await _db.ChatMessages
                .AsNoTracking()
                .CountAsync(
                    m => m.ChannelId == channel.Id
                        && m.CreatedUtc > readUtc
                        && m.AuthorUserId != userId,
                    cancellationToken);
            unreadCounts[channel.Id] = unread;
        }

        return visible
            .Select(c => new ChatChannelView(
                c.Id,
                c.Kind.ToString(),
                c.Code,
                c.Title,
                c.CreatedUtc,
                lastByChannel.GetValueOrDefault(c.Id),
                unreadCounts.GetValueOrDefault(c.Id)))
            .ToList();
    }

    public async Task<ChatChannelView> OpenDirectAsync(
        OpenDirectChatCommand command,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(command);
        var userId = RequireUserId();
        if (command.OtherUserId == userId)
        {
            throw new LogisticsException(
                LogisticsErrorKind.Validation,
                "AAA-CHAT-0001",
                "No puede abrir un chat privado consigo mismo.");
        }

        var other = await _users.FindByIdAsync(command.OtherUserId.ToString("D"))
            ?? throw new LogisticsException(
                LogisticsErrorKind.NotFound,
                "AAA-CHAT-0002",
                "Usuario destinatario no encontrado.");

        var mineProfile = await _db.EmployeeProfiles
            .AsNoTracking()
            .FirstOrDefaultAsync(value => value.UserId == userId, cancellationToken);
        var otherProfile = await _db.EmployeeProfiles
            .AsNoTracking()
            .FirstOrDefaultAsync(value => value.UserId == command.OtherUserId, cancellationToken);
        if (!AAALogistics.Domain.Floor.FloorPresenceRules.SameFloor(
                mineProfile?.Department,
                otherProfile?.Department))
        {
            throw new LogisticsException(
                LogisticsErrorKind.Forbidden,
                "AAA-CHAT-0003",
                "No se puede escribir a un trabajador de otro departamento.");
        }

        var code = DirectCode(userId, command.OtherUserId);
        var existing = await _db.ChatChannels
            .FirstOrDefaultAsync(c => c.Code == code, cancellationToken);
        if (existing is null)
        {
            var me = await _users.FindByIdAsync(userId.ToString("D"));
            var title = $"DM · {me?.UserName ?? userId.ToString("N")[..8]} ↔ {other.UserName}";
            existing = new ChatChannel(
                ChatChannelKind.Direct,
                code,
                title,
                DateTimeOffset.UtcNow);
            _db.ChatChannels.Add(existing);
            _db.ChatChannelMembers.Add(new ChatChannelMember(existing.Id, userId, DateTimeOffset.UtcNow));
            _db.ChatChannelMembers.Add(
                new ChatChannelMember(existing.Id, command.OtherUserId, DateTimeOffset.UtcNow));
            await _db.SaveChangesAsync(cancellationToken);
        }
        else
        {
            await EnsureMemberAsync(existing.Id, userId, cancellationToken);
            await EnsureMemberAsync(existing.Id, command.OtherUserId, cancellationToken);
        }

        return new ChatChannelView(
            existing.Id,
            existing.Kind.ToString(),
            existing.Code,
            existing.Title,
            existing.CreatedUtc);
    }

    public async Task<IReadOnlyList<ChatMessageView>> ListMessagesAsync(
        Guid channelId,
        DateTimeOffset? beforeUtc = null,
        int take = 50,
        CancellationToken cancellationToken = default)
    {
        var userId = RequireUserId();
        await EnsureCanAccessAsync(channelId, userId, cancellationToken);
        take = Math.Clamp(take, 1, 200);

        var query = _db.ChatMessages
            .AsNoTracking()
            .Where(m => m.ChannelId == channelId);
        if (beforeUtc is { } before)
        {
            query = query.Where(m => m.CreatedUtc < before);
        }

        var rows = await query
            .OrderByDescending(m => m.CreatedUtc)
            .Take(take)
            .ToListAsync(cancellationToken);

        return rows
            .OrderBy(m => m.CreatedUtc)
            .Select(ToView)
            .ToList();
    }

    public async Task<ChatMessageView> PostMessageAsync(
        PostChatMessageCommand command,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(command);
        var userId = RequireUserId();
        await EnsureCanAccessAsync(command.ChannelId, userId, cancellationToken);

        var user = await _users.FindByIdAsync(userId.ToString("D"))
            ?? throw new LogisticsException(
                LogisticsErrorKind.NotFound,
                "AAA-CHAT-0003",
                "Usuario autor no encontrado.");

        var message = new ChatMessage(
            command.ChannelId,
            userId,
            user.UserName ?? userId.ToString("D"),
            command.Body,
            DateTimeOffset.UtcNow,
            command.ClientApp);
        _db.ChatMessages.Add(message);
        await _db.SaveChangesAsync(cancellationToken);

        var view = ToView(message);
        await _realtime.NotifyMessageAsync(view, cancellationToken);
        return view;
    }

    public async Task MarkReadAsync(
        MarkChatReadCommand command,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(command);
        var userId = RequireUserId();
        await EnsureCanAccessAsync(command.ChannelId, userId, cancellationToken);
        var utc = command.ReadUtc ?? DateTimeOffset.UtcNow;

        var state = await _db.ChatChannelReadStates
            .FirstOrDefaultAsync(
                r => r.ChannelId == command.ChannelId && r.UserId == userId,
                cancellationToken);
        if (state is null)
        {
            _db.ChatChannelReadStates.Add(
                new ChatChannelReadState(command.ChannelId, userId, utc));
        }
        else
        {
            state.MarkRead(utc);
        }

        await _db.SaveChangesAsync(cancellationToken);
    }

    private async Task EnsureChannelAsync(
        ChatChannelKind kind,
        string code,
        string title,
        CancellationToken cancellationToken)
    {
        if (await _db.ChatChannels.AnyAsync(c => c.Code == code, cancellationToken))
        {
            return;
        }

        _db.ChatChannels.Add(new ChatChannel(kind, code, title, DateTimeOffset.UtcNow));
        await _db.SaveChangesAsync(cancellationToken);
    }

    private async Task EnsureMemberAsync(
        Guid channelId,
        Guid userId,
        CancellationToken cancellationToken)
    {
        var exists = await _db.ChatChannelMembers.AnyAsync(
            m => m.ChannelId == channelId && m.UserId == userId,
            cancellationToken);
        if (exists)
        {
            return;
        }

        _db.ChatChannelMembers.Add(new ChatChannelMember(channelId, userId, DateTimeOffset.UtcNow));
        await _db.SaveChangesAsync(cancellationToken);
    }

    public Task EnsureCanAccessChannelAsync(
        Guid channelId,
        CancellationToken cancellationToken = default) =>
        EnsureCanAccessAsync(channelId, RequireUserId(), cancellationToken);

    private async Task EnsureCanAccessAsync(
        Guid channelId,
        Guid userId,
        CancellationToken cancellationToken)
    {
        var channel = await _db.ChatChannels
            .AsNoTracking()
            .FirstOrDefaultAsync(c => c.Id == channelId, cancellationToken)
            ?? throw new LogisticsException(
                LogisticsErrorKind.NotFound,
                "AAA-CHAT-0004",
                "Canal no encontrado.");

        if (channel.Kind is ChatChannelKind.Global or ChatChannelKind.Department)
        {
            return;
        }

        var member = await _db.ChatChannelMembers.AnyAsync(
            m => m.ChannelId == channelId && m.UserId == userId,
            cancellationToken);
        if (!member)
        {
            throw new LogisticsException(
                LogisticsErrorKind.Forbidden,
                "AAA-CHAT-0005",
                "Sin acceso a este canal privado.");
        }
    }

    private Guid RequireUserId() =>
        _request.UserId
        ?? throw new LogisticsException(
            LogisticsErrorKind.Forbidden,
            "AAA-CHAT-0006",
            "Usuario no autenticado.");

    private static string DirectCode(Guid a, Guid b)
    {
        var first = a.CompareTo(b) <= 0 ? a : b;
        var second = a.CompareTo(b) <= 0 ? b : a;
        return string.Create(
            System.Globalization.CultureInfo.InvariantCulture,
            $"dm:{first:D}:{second:D}");
    }

    private static ChatMessageView ToView(ChatMessage message) =>
        new(
            message.Id,
            message.ChannelId,
            message.AuthorUserId,
            message.AuthorUserName,
            message.Body,
            message.CreatedUtc,
            message.ClientApp);

    private sealed class NoOpChatRealtime : IChatRealtime
    {
        public Task NotifyMessageAsync(
            ChatMessageView message,
            CancellationToken cancellationToken = default)
        {
            _ = message;
            cancellationToken.ThrowIfCancellationRequested();
            return Task.CompletedTask;
        }
    }
}
