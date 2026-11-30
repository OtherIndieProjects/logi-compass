using AAALogistics.Application.Chat;
using AAALogistics.Application.Logistics;
using AAALogistics.Contracts;
using AAALogistics.Domain.Security;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace AAALogistics.Api.Hosting;

internal static class ChatEndpointRouteBuilderExtensions
{
    public static RouteGroupBuilder MapChatEndpoints(this RouteGroupBuilder endpoints)
    {
        endpoints.MapGet(
                "/chat/channels",
                (IChatService chat, CancellationToken cancellationToken) =>
                    ExecuteAsync(async () =>
                    {
                        var rows = await chat.ListChannelsAsync(cancellationToken);
                        return rows.Select(ToChannelResponse).ToArray();
                    }))
            .RequireAuthorization(AppPermissions.ChatRead);

        endpoints.MapPost(
                "/chat/direct",
                (
                    OpenDirectChatRequest request,
                    IChatService chat,
                    CancellationToken cancellationToken) =>
                    ExecuteAsync(
                        async () =>
                        {
                            var channel = await chat.OpenDirectAsync(
                                new OpenDirectChatCommand(request.OtherUserId),
                                cancellationToken);
                            return ToChannelResponse(channel);
                        },
                        StatusCodes.Status201Created))
            .RequireAuthorization(AppPermissions.ChatPost);

        endpoints.MapGet(
                "/chat/channels/{channelId:guid}/messages",
                (
                    Guid channelId,
                    DateTimeOffset? beforeUtc,
                    int? take,
                    IChatService chat,
                    CancellationToken cancellationToken) =>
                    ExecuteAsync(async () =>
                    {
                        var rows = await chat.ListMessagesAsync(
                            channelId,
                            beforeUtc,
                            take ?? 50,
                            cancellationToken);
                        return rows.Select(ToMessageResponse).ToArray();
                    }))
            .RequireAuthorization(AppPermissions.ChatRead);

        endpoints.MapPost(
                "/chat/channels/{channelId:guid}/messages",
                (
                    Guid channelId,
                    PostChatMessageRequest request,
                    IChatService chat,
                    CancellationToken cancellationToken) =>
                    ExecuteAsync(
                        async () =>
                        {
                            var created = await chat.PostMessageAsync(
                                new PostChatMessageCommand(
                                    channelId,
                                    request.Body,
                                    request.ClientApp),
                                cancellationToken);
                            return ToMessageResponse(created);
                        },
                        StatusCodes.Status201Created))
            .RequireAuthorization(AppPermissions.ChatPost);

        endpoints.MapPost(
                "/chat/channels/{channelId:guid}/read",
                (
                    Guid channelId,
                    MarkChatReadRequest? request,
                    IChatService chat,
                    CancellationToken cancellationToken) =>
                    ExecuteAsync(async () =>
                    {
                        await chat.MarkReadAsync(
                            new MarkChatReadCommand(channelId, request?.ReadUtc),
                            cancellationToken);
                        return new { read = true };
                    }))
            .RequireAuthorization(AppPermissions.ChatRead);

        return endpoints;
    }

    private static ChatChannelResponse ToChannelResponse(ChatChannelView value) =>
        new(
            value.Id,
            value.Kind,
            value.Code,
            value.Title,
            value.CreatedUtc,
            value.LastMessageUtc,
            value.UnreadCount);

    private static ChatMessageResponse ToMessageResponse(ChatMessageView value) =>
        new(
            value.Id,
            value.ChannelId,
            value.AuthorUserId,
            value.AuthorUserName,
            value.Body,
            value.CreatedUtc,
            value.ClientApp);

    private static async Task<IResult> ExecuteAsync<T>(
        Func<Task<T>> action,
        int successStatusCode = StatusCodes.Status200OK)
    {
        try
        {
            var value = await action();
            return Results.Json(value, statusCode: successStatusCode);
        }
        catch (LogisticsException exception)
        {
            var status = exception.Kind switch
            {
                LogisticsErrorKind.NotFound => StatusCodes.Status404NotFound,
                LogisticsErrorKind.Conflict => StatusCodes.Status409Conflict,
                LogisticsErrorKind.Forbidden => StatusCodes.Status403Forbidden,
                _ => StatusCodes.Status400BadRequest,
            };
            return Results.Problem(
                statusCode: status,
                title: exception.Message,
                type: $"https://errors.aaalogistics.local/{exception.Code}",
                extensions: new Dictionary<string, object?>
                {
                    ["code"] = exception.Code,
                });
        }
        catch (ArgumentException exception)
        {
            return ApiProblems.Validation(exception);
        }
    }
}
