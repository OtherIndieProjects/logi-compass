using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using AAALogistics.Contracts;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace AAALogistics.Integration.Tests;

public sealed class ChatApiTests : IAsyncLifetime
{
    private const string AdminUserName = "phase1-admin";
    private const string AdminPassword = "phase1-test-password";

    private readonly ChatApiFactory _factory = new();
    private HttpClient _client = null!;
    private bool _started;
    private bool _databaseAvailable;

    public async Task InitializeAsync()
    {
        try
        {
            await _factory.PrepareDatabaseAsync();
            _client = _factory.CreateClient();
            _started = true;
            _databaseAvailable = true;
        }
        catch (NpgsqlException exception)
        {
            _databaseAvailable = DatabaseAvailability.RequireOrUnavailable(exception);
        }
        catch (TimeoutException exception)
        {
            _databaseAvailable = DatabaseAvailability.RequireOrUnavailable(exception);
        }
    }

    public async Task DisposeAsync()
    {
        if (_started)
        {
            _client.Dispose();
            await _factory.DisposeAsync();
        }

        if (_databaseAvailable)
        {
            await _factory.CleanupAsync();
        }
    }

    [SkippableFact]
    public async Task Chat_Global_Post_And_List_Roundtrip()
    {
        DatabaseAvailability.SkipIfUnavailable(_databaseAvailable);

        await LoginAsync();

        var channels = await _client.GetFromJsonAsync<ChatChannelResponse[]>(
            ApiRoutes.InternalChatChannels);
        Assert.NotNull(channels);
        Assert.Contains(channels, c => c.Code == "global");
        Assert.Contains(channels, c => c.Code == "dept:productos");
        Assert.Contains(channels, c => c.Code == "dept:vehiculos");
        Assert.Contains(channels, c => c.Code == "dept:ventas");

        var global = channels.First(c => c.Code == "global");
        using var post = await _client.PostAsJsonAsync(
            ApiRoutes.InternalChatChannelMessages(global.Id),
            new PostChatMessageRequest("Hola desde test de integración", "studio"));
        Assert.Equal(HttpStatusCode.Created, post.StatusCode);
        var created = await post.Content.ReadFromJsonAsync<ChatMessageResponse>();
        Assert.NotNull(created);
        Assert.Equal(global.Id, created.ChannelId);
        Assert.Contains("Hola", created.Body, StringComparison.Ordinal);
        Assert.Equal("studio", created.ClientApp);

        var messages = await _client.GetFromJsonAsync<ChatMessageResponse[]>(
            ApiRoutes.InternalChatChannelMessages(global.Id));
        Assert.NotNull(messages);
        Assert.Contains(messages, m => m.Id == created.Id);

        using var read = await _client.PostAsJsonAsync(
            ApiRoutes.InternalChatChannelRead(global.Id),
            new MarkChatReadRequest());
        Assert.Equal(HttpStatusCode.OK, read.StatusCode);
    }

    [SkippableFact]
    public async Task ChatHub_Subscribe_UnknownChannel_IsRejected()
    {
        DatabaseAvailability.SkipIfUnavailable(_databaseAvailable);

        var token = await LoginAsync();
        var unknownId = Guid.CreateVersion7();

        await using var connection = new Microsoft.AspNetCore.SignalR.Client.HubConnectionBuilder()
            .WithUrl(
                new Uri(_client.BaseAddress!, ApiRoutes.InternalHubChat.TrimStart('/')),
                options =>
                {
                    options.HttpMessageHandlerFactory = _ => _factory.Server.CreateHandler();
                    options.AccessTokenProvider = () => Task.FromResult<string?>(token);
                })
            .Build();

        await connection.StartAsync();
        var ex = await Assert.ThrowsAsync<Microsoft.AspNetCore.SignalR.HubException>(
            () => connection.InvokeAsync("SubscribeChannel", unknownId.ToString("D")));
        Assert.Contains("Canal no encontrado", ex.Message, StringComparison.OrdinalIgnoreCase);
    }

    [SkippableFact]
    public async Task ChatHub_Subscribe_Global_Succeeds()
    {
        DatabaseAvailability.SkipIfUnavailable(_databaseAvailable);

        var token = await LoginAsync();
        var channels = await _client.GetFromJsonAsync<ChatChannelResponse[]>(
            ApiRoutes.InternalChatChannels);
        Assert.NotNull(channels);
        var global = channels.First(c => c.Code == "global");

        await using var connection = new Microsoft.AspNetCore.SignalR.Client.HubConnectionBuilder()
            .WithUrl(
                new Uri(_client.BaseAddress!, ApiRoutes.InternalHubChat.TrimStart('/')),
                options =>
                {
                    options.HttpMessageHandlerFactory = _ => _factory.Server.CreateHandler();
                    options.AccessTokenProvider = () => Task.FromResult<string?>(token);
                })
            .Build();

        await connection.StartAsync();
        await connection.InvokeAsync("SubscribeChannel", global.Id.ToString("D"));
    }

    [SkippableFact]
    public async Task ChatHub_Subscribe_ForeignDirect_IsRejected()
    {
        DatabaseAvailability.SkipIfUnavailable(_databaseAvailable);

        var token = await LoginAsync();
        Guid foreignChannelId;
        await using (var scope = _factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider
                .GetRequiredService<AAALogistics.Infrastructure.Persistence.ApplicationDbContext>();
            var channel = new AAALogistics.Domain.Chat.ChatChannel(
                AAALogistics.Domain.Chat.ChatChannelKind.Direct,
                string.Create(
                    CultureInfo.InvariantCulture,
                    $"dm:foreign:{Guid.CreateVersion7():N}"),
                "DM ajeno (test)",
                DateTimeOffset.UtcNow);
            db.ChatChannels.Add(channel);
            await db.SaveChangesAsync();
            foreignChannelId = channel.Id;
        }

        await using var connection = new HubConnectionBuilder()
            .WithUrl(
                new Uri(_client.BaseAddress!, ApiRoutes.InternalHubChat.TrimStart('/')),
                options =>
                {
                    options.HttpMessageHandlerFactory = _ => _factory.Server.CreateHandler();
                    options.AccessTokenProvider = () => Task.FromResult<string?>(token);
                })
            .Build();

        await connection.StartAsync();
        var ex = await Assert.ThrowsAsync<Microsoft.AspNetCore.SignalR.HubException>(
            () => connection.InvokeAsync("SubscribeChannel", foreignChannelId.ToString("D")));
        Assert.Contains("Sin acceso", ex.Message, StringComparison.OrdinalIgnoreCase);
    }

    [SkippableFact]
    public async Task ChatRest_ForeignDirect_GetPostRead_AreForbidden()
    {
        DatabaseAvailability.SkipIfUnavailable(_databaseAvailable);

        await LoginAsync();
        Guid foreignChannelId;
        await using (var scope = _factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider
                .GetRequiredService<AAALogistics.Infrastructure.Persistence.ApplicationDbContext>();
            var channel = new AAALogistics.Domain.Chat.ChatChannel(
                AAALogistics.Domain.Chat.ChatChannelKind.Direct,
                string.Create(
                    CultureInfo.InvariantCulture,
                    $"dm:foreign-rest:{Guid.CreateVersion7():N}"),
                "DM ajeno REST (test)",
                DateTimeOffset.UtcNow);
            db.ChatChannels.Add(channel);
            await db.SaveChangesAsync();
            foreignChannelId = channel.Id;
        }

        using var get = await _client.GetAsync(
            ApiRoutes.InternalChatChannelMessages(foreignChannelId));
        Assert.Equal(HttpStatusCode.Forbidden, get.StatusCode);

        using var post = await _client.PostAsJsonAsync(
            ApiRoutes.InternalChatChannelMessages(foreignChannelId),
            new PostChatMessageRequest("no debe pasar", "studio"));
        Assert.Equal(HttpStatusCode.Forbidden, post.StatusCode);

        using var read = await _client.PostAsJsonAsync(
            ApiRoutes.InternalChatChannelRead(foreignChannelId),
            new MarkChatReadRequest());
        Assert.Equal(HttpStatusCode.Forbidden, read.StatusCode);
    }

    private async Task<string> LoginAsync()
    {
        using var response = await _client.PostAsJsonAsync(
            ApiRoutes.InternalLogin,
            new LoginRequest(AdminUserName, AdminPassword));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var payload = await response.Content.ReadFromJsonAsync<LoginResponse>();
        Assert.NotNull(payload);
        _client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", payload.AccessToken);
        return payload.AccessToken;
    }

    private sealed class ChatApiFactory : WebApplicationFactory<Program>
    {
        private const string BaseConnectionString =
            "Host=127.0.0.1;Port=5432;Database=aaalogistics;Username=aaa_app;Password=aaa_dev_only_change_me";

        private readonly string _schemaName = string.Create(
            CultureInfo.InvariantCulture,
            $"integration_{Guid.CreateVersion7():N}");

        private readonly string _runtimeDirectory = Path.Combine(
            Path.GetTempPath(),
            "aaa-logistics-tests",
            Guid.CreateVersion7().ToString("N", CultureInfo.InvariantCulture));

        private readonly Dictionary<string, string?> _originalEnvironment =
            new(StringComparer.Ordinal);

        public ChatApiFactory()
        {
            SetEnvironment(
                "ConnectionStrings__Default",
                $"{BaseConnectionString};Search Path={_schemaName};Pooling=false");
            SetEnvironment("FirstBoot__AdminUserName", AdminUserName);
            SetEnvironment("FirstBoot__AdminPassword", AdminPassword);
            SetEnvironment("Jwt__SigningKeyPath", Path.Combine(_runtimeDirectory, "jwt.key"));
            SetEnvironment("Audit__PiiMasterKeyPath", Path.Combine(_runtimeDirectory, "pii-master.key"));
            SetEnvironment("Backups__Directory", Path.Combine(_runtimeDirectory, "backups"));
            SetEnvironment("Backups__EncryptionKeyPath", Path.Combine(_runtimeDirectory, "backup.key"));
            SetEnvironment("Email__Mode", "Disabled");
            SetEnvironment(
                AAALogistics.Host.Hosting.SingleInstanceLock.DisableEnvironmentVariable,
                "true");
        }

        public async Task PrepareDatabaseAsync()
        {
            await using var connection = new NpgsqlConnection($"{BaseConnectionString};Pooling=false");
            await connection.OpenAsync();
            using var commandBuilder = new NpgsqlCommandBuilder();
            var quotedSchema = commandBuilder.QuoteIdentifier(_schemaName);
            await using var command = new NpgsqlCommand($"CREATE SCHEMA {quotedSchema}", connection);
            await command.ExecuteNonQueryAsync();
        }

        public async Task CleanupAsync()
        {
            try
            {
                NpgsqlConnection.ClearAllPools();
                await using var connection = new NpgsqlConnection($"{BaseConnectionString};Pooling=false");
                await connection.OpenAsync();
                using var commandBuilder = new NpgsqlCommandBuilder();
                var quotedSchema = commandBuilder.QuoteIdentifier(_schemaName);
                await using var command = new NpgsqlCommand(
                    $"DROP SCHEMA IF EXISTS {quotedSchema} CASCADE",
                    connection);
                await command.ExecuteNonQueryAsync();
            }
            finally
            {
                foreach (var (name, value) in _originalEnvironment)
                {
                    Environment.SetEnvironmentVariable(name, value);
                }

                if (Directory.Exists(_runtimeDirectory))
                {
                    Directory.Delete(_runtimeDirectory, recursive: true);
                }
            }
        }

        private void SetEnvironment(string name, string value)
        {
            _originalEnvironment[name] = Environment.GetEnvironmentVariable(name);
            Environment.SetEnvironmentVariable(name, value);
        }
    }
}
