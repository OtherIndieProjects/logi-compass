using AAALogistics.Domain.Catalog;
using AAALogistics.Domain.Common;

namespace AAALogistics.Domain.Chat;

public enum ChatChannelKind
{
    Global = 0,
    Direct = 1,
    Department = 2,
}

public sealed class ChatChannel : Entity
{
    private ChatChannel()
    {
    }

    public ChatChannel(
        ChatChannelKind kind,
        string code,
        string title,
        DateTimeOffset createdUtc)
    {
        Kind = kind;
        Code = UnitOfMeasure.Required(code, nameof(code), 80);
        Title = UnitOfMeasure.Required(title, nameof(title), 120);
        CreatedUtc = createdUtc;
    }

    public ChatChannelKind Kind { get; private set; }

    public string Code { get; private set; } = string.Empty;

    public string Title { get; private set; } = string.Empty;

    public DateTimeOffset CreatedUtc { get; private set; }
}

public sealed class ChatChannelMember : Entity
{
    private ChatChannelMember()
    {
    }

    public ChatChannelMember(
        Guid channelId,
        Guid userId,
        DateTimeOffset joinedUtc)
    {
        ChannelId = channelId == Guid.Empty
            ? throw new ArgumentException("Canal obligatorio.", nameof(channelId))
            : channelId;
        UserId = userId == Guid.Empty
            ? throw new ArgumentException("Usuario obligatorio.", nameof(userId))
            : userId;
        JoinedUtc = joinedUtc;
    }

    public Guid ChannelId { get; private set; }

    public Guid UserId { get; private set; }

    public DateTimeOffset JoinedUtc { get; private set; }
}

public sealed class ChatMessage : Entity
{
    public const int MaxBodyLength = 4000;

    private ChatMessage()
    {
    }

    public ChatMessage(
        Guid channelId,
        Guid authorUserId,
        string authorUserName,
        string body,
        DateTimeOffset createdUtc,
        string? clientApp = null)
    {
        ChannelId = channelId == Guid.Empty
            ? throw new ArgumentException("Canal obligatorio.", nameof(channelId))
            : channelId;
        AuthorUserId = authorUserId == Guid.Empty
            ? throw new ArgumentException("Autor obligatorio.", nameof(authorUserId))
            : authorUserId;
        AuthorUserName = UnitOfMeasure.Required(authorUserName, nameof(authorUserName), 100);
        Body = UnitOfMeasure.Required(body, nameof(body), MaxBodyLength);
        CreatedUtc = createdUtc;
        ClientApp = string.IsNullOrWhiteSpace(clientApp)
            ? null
            : UnitOfMeasure.Required(clientApp.Trim(), nameof(clientApp), 40);
    }

    public Guid ChannelId { get; private set; }

    public Guid AuthorUserId { get; private set; }

    public string AuthorUserName { get; private set; } = string.Empty;

    public string Body { get; private set; } = string.Empty;

    public DateTimeOffset CreatedUtc { get; private set; }

    public string? ClientApp { get; private set; }
}

public sealed class ChatChannelReadState : Entity
{
    private ChatChannelReadState()
    {
    }

    public ChatChannelReadState(
        Guid channelId,
        Guid userId,
        DateTimeOffset lastReadUtc)
    {
        ChannelId = channelId == Guid.Empty
            ? throw new ArgumentException("Canal obligatorio.", nameof(channelId))
            : channelId;
        UserId = userId == Guid.Empty
            ? throw new ArgumentException("Usuario obligatorio.", nameof(userId))
            : userId;
        LastReadUtc = lastReadUtc;
    }

    public Guid ChannelId { get; private set; }

    public Guid UserId { get; private set; }

    public DateTimeOffset LastReadUtc { get; private set; }

    public void MarkRead(DateTimeOffset utc) => LastReadUtc = utc;
}
