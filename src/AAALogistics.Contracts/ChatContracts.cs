namespace AAALogistics.Contracts;

public sealed record ChatChannelResponse(
    Guid Id,
    string Kind,
    string Code,
    string Title,
    DateTimeOffset CreatedUtc,
    DateTimeOffset? LastMessageUtc = null,
    int UnreadCount = 0);

public sealed record ChatMessageResponse(
    Guid Id,
    Guid ChannelId,
    Guid AuthorUserId,
    string AuthorUserName,
    string Body,
    DateTimeOffset CreatedUtc,
    string? ClientApp = null);

public sealed record PostChatMessageRequest(
    string Body,
    string? ClientApp = null);

public sealed record OpenDirectChatRequest(Guid OtherUserId);

public sealed record MarkChatReadRequest(DateTimeOffset? ReadUtc = null);
