using AAALogistics.Infrastructure.Configuration;
using Microsoft.Extensions.Options;

namespace AAALogistics.Host.Hosting;

public sealed class SurfaceIsolationMiddleware(
    RequestDelegate next,
    IOptions<ListenerOptions> listeners)
{
    private readonly RequestDelegate _next =
        next ?? throw new ArgumentNullException(nameof(next));

    private readonly int _internalPort =
        ListenerAddress.Parse(
            listeners?.Value.InternalUrl
            ?? throw new ArgumentNullException(nameof(listeners))).Port;

    private readonly int _portalPort =
        ListenerAddress.Parse(
            listeners.Value.PortalUrl).Port;

    public async Task InvokeAsync(HttpContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        var port = context.Connection.LocalPort;
        var path = context.Request.Path;
        if (port == _portalPort && !IsPortalAllowed(path))
        {
            context.Response.StatusCode = StatusCodes.Status404NotFound;
            return;
        }

        if (port == _internalPort && !IsInternalAllowed(path))
        {
            context.Response.StatusCode = StatusCodes.Status404NotFound;
            return;
        }

        await _next(context);
    }

    /// <summary>Portal B2B: solo API portal + health. Sin hubs, OpenAPI ni Scalar.</summary>
    private static bool IsPortalAllowed(PathString path) =>
        path.StartsWithSegments("/health")
        || path.StartsWithSegments("/api/v1/portal");

    /// <summary>Interno: API interna + health + OpenAPI/Scalar + hubs SignalR.</summary>
    private static bool IsInternalAllowed(PathString path) =>
        path.StartsWithSegments("/health")
        || path.StartsWithSegments("/openapi")
        || path.StartsWithSegments("/scalar")
        || path.StartsWithSegments("/hubs")
        || path.StartsWithSegments("/api/v1/internal");
}
