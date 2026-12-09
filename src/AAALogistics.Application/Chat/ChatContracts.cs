namespace AAALogistics.Application.Chat;

public sealed record ChatChannelView(
    Guid Id,
    string Kind,
    string Code,
    string Title,
    DateTimeOffset CreatedUtc,
    DateTimeOffset? LastMessageUtc = null,
    int UnreadCount = 0);

public sealed record ChatMessageView(
    Guid Id,
    Guid ChannelId,
    Guid AuthorUserId,
    string AuthorUserName,
    string Body,
    DateTimeOffset CreatedUtc,
    string? ClientApp = null);

public sealed record PostChatMessageCommand(
    Guid ChannelId,
    string Body,
    string? ClientApp = null);

public sealed record OpenDirectChatCommand(Guid OtherUserId);

public sealed record MarkChatReadCommand(
    Guid ChannelId,
    DateTimeOffset? ReadUtc = null);

public interface IChatRealtime
{
    Task NotifyMessageAsync(
        ChatMessageView message,
        CancellationToken cancellationToken = default);
}

public interface IChatService
{
    Task EnsureSystemChannelsAsync(CancellationToken cancellationToken = default);

    Task<IReadOnlyList<ChatChannelView>> ListChannelsAsync(
        CancellationToken cancellationToken = default);

    Task<ChatChannelView> OpenDirectAsync(
        OpenDirectChatCommand command,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<ChatMessageView>> ListMessagesAsync(
        Guid channelId,
        DateTimeOffset? beforeUtc = null,
        int take = 50,
        CancellationToken cancellationToken = default);

    Task<ChatMessageView> PostMessageAsync(
        PostChatMessageCommand command,
        CancellationToken cancellationToken = default);

    Task MarkReadAsync(
        MarkChatReadCommand command,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Fail-closed: global/department OK; DM exige membresía. Usado por REST y SignalR SubscribeChannel.
    /// </summary>
    Task EnsureCanAccessChannelAsync(
        Guid channelId,
        CancellationToken cancellationToken = default);
}
