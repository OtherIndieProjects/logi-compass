using Microsoft.AspNetCore.Components.Server.Circuits;
using Microsoft.AspNetCore.Http;

namespace AAALogistics.Portal.Services;

/// <summary>
/// Carga la cookie HttpOnly en la sesión del circuito. El token no se escribe en el HTML.
/// </summary>
public sealed class PortalCircuitHandler(
    IHttpContextAccessor httpContextAccessor,
    PortalHostingMode hosting,
    PortalSession session) : CircuitHandler
{
    public override Task OnCircuitOpenedAsync(Circuit circuit, CancellationToken cancellationToken)
    {
        if (hosting.LocalhostOnly || session.IsAuthenticated)
        {
            return Task.CompletedTask;
        }

        var http = httpContextAccessor.HttpContext;
        if (http is null)
        {
            return Task.CompletedTask;
        }

        var snapshot = PortalAuthCookies.Read(http.Request);
        if (string.IsNullOrEmpty(snapshot.AccessToken))
        {
            return Task.CompletedTask;
        }

        session.Remember(
            snapshot.UserName ?? string.Empty,
            snapshot.AccessToken,
            snapshot.CustomerId,
            snapshot.RefreshToken);
        return Task.CompletedTask;
    }
}
