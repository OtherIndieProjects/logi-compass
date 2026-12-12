using AAALogistics.Contracts;

namespace AAALogistics.Portal.Services;

public sealed record PortalCookieSnapshot(
    string? AccessToken,
    string? RefreshToken,
    string? UserName,
    Guid? CustomerId);

/// <summary>
/// JWT de portal en cookies HttpOnly. El script de la página no puede leerlas.
/// </summary>
public static class PortalAuthCookies
{
    public const string Access = "aaa_portal_access";
    public const string Refresh = "aaa_portal_refresh";
    public const string User = "aaa_portal_user";
    public const string Customer = "aaa_portal_customer";
    public const string StateKey = "portal-session";

    public static void Write(HttpContext context, string userName, LoginResponse login)
    {
        var options = CreateOptions(context, login.RefreshExpiresAtUtc);
        context.Response.Cookies.Append(Access, login.AccessToken, options);
        context.Response.Cookies.Append(Refresh, login.RefreshToken, options);
        context.Response.Cookies.Append(User, Uri.EscapeDataString(userName), options);
        if (login.CustomerId is Guid customerId)
        {
            context.Response.Cookies.Append(Customer, customerId.ToString("D"), options);
        }
    }

    public static PortalCookieSnapshot Read(HttpRequest request)
    {
        request.Cookies.TryGetValue(Access, out var access);
        request.Cookies.TryGetValue(Refresh, out var refresh);
        request.Cookies.TryGetValue(User, out var user);
        Guid? customerId = null;
        if (request.Cookies.TryGetValue(Customer, out var customer)
            && Guid.TryParse(customer, out var parsed))
        {
            customerId = parsed;
        }

        var userName = string.IsNullOrEmpty(user) ? null : Uri.UnescapeDataString(user);
        return new PortalCookieSnapshot(access, refresh, userName, customerId);
    }

    public static void Clear(HttpContext context)
    {
        var options = CreateOptions(context, DateTimeOffset.UtcNow);
        context.Response.Cookies.Delete(Access, options);
        context.Response.Cookies.Delete(Refresh, options);
        context.Response.Cookies.Delete(User, options);
        context.Response.Cookies.Delete(Customer, options);
    }

    private static CookieOptions CreateOptions(HttpContext context, DateTimeOffset expiresUtc)
    {
        var lifetime = expiresUtc - DateTimeOffset.UtcNow;
        if (lifetime < TimeSpan.FromMinutes(5))
        {
            lifetime = TimeSpan.FromHours(8);
        }

        return new CookieOptions
        {
            HttpOnly = true,
            Secure = context.Request.IsHttps,
            SameSite = SameSiteMode.Lax,
            Path = "/",
            IsEssential = true,
            MaxAge = lifetime,
        };
    }
}
