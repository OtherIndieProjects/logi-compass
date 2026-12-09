using AAALogistics.Portal.Components;
using AAALogistics.Portal.Services;
using Microsoft.AspNetCore.Antiforgery;

var builder = WebApplication.CreateBuilder(args);

var apiBaseUrl = builder.Configuration["Api:BaseUrl"];
if (string.IsNullOrWhiteSpace(apiBaseUrl))
{
    apiBaseUrl = "http://127.0.0.1:5089";
}

builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents();
builder.Services.AddHttpClient(
    "portal-api",
    client =>
    {
        client.BaseAddress = new Uri(apiBaseUrl.TrimEnd('/') + "/");
        client.Timeout = TimeSpan.FromSeconds(30);
    });
builder.Services.AddHttpContextAccessor();
builder.Services.AddSingleton<PortalHostingMode>();
builder.Services.AddScoped<PortalSession>();
builder.Services.AddScoped<PortalApiClient>();
builder.Services.AddScoped<Microsoft.AspNetCore.Components.Server.Circuits.CircuitHandler, PortalCircuitHandler>();

var app = builder.Build();

// Configure the HTTP request pipeline.
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
    // The default HSTS value is 30 days. You may want to change this for production scenarios, see https://aka.ms/aspnetcore-hsts.
    app.UseHsts();
}
app.UseStatusCodePagesWithReExecute("/not-found", createScopeForStatusCodePages: true);
app.UseHttpsRedirection();
app.Use(async (context, next) =>
{
    // CSP pragmática. Fuera de localhost, el BFF escribe el JWT en una cookie HttpOnly.
    context.Response.Headers.ContentSecurityPolicy =
        "default-src 'self'; script-src 'self'; style-src 'self' 'unsafe-inline'; "
        + "img-src 'self' data:; connect-src 'self' ws: wss:; object-src 'none'; "
        + "base-uri 'self'; form-action 'self'; frame-ancestors 'none'";
    context.Response.Headers.XContentTypeOptions = "nosniff";
    context.Response.Headers["Referrer-Policy"] = "no-referrer";
    await next(context);
});

app.UseAntiforgery();

app.MapPost("/bff/login", async (
    HttpContext context,
    IAntiforgery antiforgery,
    PortalApiClient api,
    PortalHostingMode hosting) =>
{
    if (hosting.LocalhostOnly)
    {
        return Results.NotFound();
    }

    try
    {
        await antiforgery.ValidateRequestAsync(context);
    }
    catch (AntiforgeryValidationException)
    {
        return Results.Redirect("/acceso?error=" + Uri.EscapeDataString(
            "La solicitud de acceso no es válida. Recargue la página."));
    }

    var form = await context.Request.ReadFormAsync(context.RequestAborted);
    var userName = form["userName"].ToString().Trim();
    var password = form["password"].ToString();
    if (userName.Length == 0 || password.Length == 0)
    {
        return Results.Redirect("/acceso?error=" + Uri.EscapeDataString(
            "Indique usuario y contraseña."));
    }

    try
    {
        var login = await api.LoginAsync(userName, password, context.RequestAborted);
        PortalAuthCookies.Write(context, userName, login);
        return Results.Redirect("/acceso?ok=1");
    }
    catch (Exception exception) when (exception is PortalApiException
        or HttpRequestException
        or TaskCanceledException)
    {
        var message = exception is TaskCanceledException
            ? "El servidor no respondió a tiempo."
            : exception.Message;
        if (message.Length > 240)
        {
            message = message[..240];
        }

        return Results.Redirect("/acceso?error=" + Uri.EscapeDataString(message));
    }
});

app.MapPost("/bff/logout", async (
    HttpContext context,
    IAntiforgery antiforgery,
    PortalApiClient api,
    PortalHostingMode hosting) =>
{
    if (hosting.LocalhostOnly)
    {
        return Results.NotFound();
    }

    try
    {
        await antiforgery.ValidateRequestAsync(context);
    }
    catch (AntiforgeryValidationException)
    {
        return Results.Redirect("/acceso");
    }

    var snapshot = PortalAuthCookies.Read(context.Request);
    if (!string.IsNullOrEmpty(snapshot.AccessToken)
        && !string.IsNullOrEmpty(snapshot.RefreshToken))
    {
        try
        {
            await api.LogoutAsync(
                snapshot.AccessToken,
                snapshot.RefreshToken,
                context.RequestAborted);
        }
        catch (Exception exception) when (exception is PortalApiException
            or HttpRequestException
            or TaskCanceledException)
        {
            // La cookie se borra aunque el API no confirme el logout.
        }
    }

    PortalAuthCookies.Clear(context);
    return Results.Redirect("/acceso");
});

app.MapPost("/bff/refresh", async (
    HttpContext context,
    IAntiforgery antiforgery,
    PortalApiClient api,
    PortalHostingMode hosting) =>
{
    if (hosting.LocalhostOnly)
    {
        return Results.NotFound();
    }

    try
    {
        await antiforgery.ValidateRequestAsync(context);
    }
    catch (AntiforgeryValidationException)
    {
        return Results.Redirect("/acceso?error=" + Uri.EscapeDataString(
            "No se pudo renovar la sesión. Recargue la página."));
    }

    var snapshot = PortalAuthCookies.Read(context.Request);
    if (string.IsNullOrEmpty(snapshot.RefreshToken))
    {
        return Results.Redirect("/acceso?error=" + Uri.EscapeDataString("No hay refresh token."));
    }

    try
    {
        var login = await api.RefreshAsync(snapshot.RefreshToken, context.RequestAborted);
        PortalAuthCookies.Write(context, snapshot.UserName ?? "cliente", login);
        return Results.Redirect("/acceso?ok=1");
    }
    catch (Exception exception) when (exception is PortalApiException
        or HttpRequestException
        or TaskCanceledException)
    {
        PortalAuthCookies.Clear(context);
        return Results.Redirect("/acceso?error=" + Uri.EscapeDataString(
            "No se pudo renovar la sesión."));
    }
});

app.MapStaticAssets();
app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode();

app.Run();
