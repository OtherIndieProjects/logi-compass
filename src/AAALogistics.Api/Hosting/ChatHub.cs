using AAALogistics.Application.Authentication;
using AAALogistics.Application.Chat;
using AAALogistics.Application.Logistics;
using AAALogistics.Domain.Security;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;

namespace AAALogistics.Api.Hosting;

[Authorize(Policy = AuthorizationPolicyNames.InternalApi)]
public sealed class ChatHub(IChatService chat) : Hub
{
    private readonly IChatService _chat =
        chat ?? throw new ArgumentNullException(nameof(chat));

    public async Task SubscribeChannel(string channelId)
    {
        if (Context.User?.HasClaim(JwtClaimNames.Permission, AppPermissions.ChatRead) != true)
        {
            throw new HubException("Sin permiso Chat.Read.");
        }

        if (!Guid.TryParse(channelId, out var id))
        {
            throw new HubException("Identificador de canal inválido.");
        }

        try
        {
            await _chat.EnsureCanAccessChannelAsync(id, Context.ConnectionAborted);
        }
        catch (LogisticsException ex)
        {
            throw new HubException(ex.Message);
        }

        await Groups.AddToGroupAsync(Context.ConnectionId, ChannelGroup(id));
    }

    public Task UnsubscribeChannel(string channelId) =>
        Groups.RemoveFromGroupAsync(Context.ConnectionId, ChannelGroup(channelId));

    public static string ChannelGroup(string channelId) =>
        Guid.TryParse(channelId, out var id)
            ? $"chat:{id:D}"
            : $"chat:{channelId.Trim()}";

    public static string ChannelGroup(Guid channelId) =>
        $"chat:{channelId:D}";
}

public sealed class SignalRChatRealtime(IHubContext<ChatHub> hub) : IChatRealtime
{
    private readonly IHubContext<ChatHub> _hub =
        hub ?? throw new ArgumentNullException(nameof(hub));

    public Task NotifyMessageAsync(
        ChatMessageView message,
        CancellationToken cancellationToken = default) =>
        _hub.Clients
            .Group(ChatHub.ChannelGroup(message.ChannelId))
            .SendAsync("chatMessage", message, cancellationToken);
}
