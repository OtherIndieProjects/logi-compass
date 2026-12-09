using System.Net;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;

namespace AAALogistics.Portal.Services;

/// <summary>
/// Localhost-only keeps the circuit token in memory. Any other binding uses the HttpOnly cookie.
/// </summary>
public sealed class PortalHostingMode(IServer server, IConfiguration configuration)
{
    private readonly IServer _server = server;
    private readonly IConfiguration _configuration = configuration;

    public bool LocalhostOnly
    {
        get
        {
            var addresses = _server.Features.Get<IServerAddressesFeature>()?.Addresses;
            if (addresses is { Count: > 0 })
            {
                return addresses.All(IsLoopbackUrl);
            }

            var configured = _configuration["ASPNETCORE_URLS"]
                ?? Environment.GetEnvironmentVariable("ASPNETCORE_URLS");
            if (string.IsNullOrWhiteSpace(configured))
            {
                return false;
            }

            var urls = configured.Split(
                ';',
                StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            return urls.Length > 0 && urls.All(IsLoopbackUrl);
        }
    }

    private static bool IsLoopbackUrl(string address)
    {
        if (!Uri.TryCreate(address, UriKind.Absolute, out var uri))
        {
            return false;
        }

        var host = uri.IdnHost.Trim('[', ']');
        if (host.Equals("localhost", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        return IPAddress.TryParse(host, out var ip) && IPAddress.IsLoopback(ip);
    }
}
