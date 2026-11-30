using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using AAALogistics.Contracts;
using Microsoft.AspNetCore.Mvc.Testing;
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
        catch (NpgsqlException)
        {
            _databaseAvailable = false;
        }
        catch (TimeoutException)
        {
            _databaseAvailable = false;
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

    [Fact]
    public async Task Chat_Global_Post_And_List_Roundtrip()
    {
        if (!_databaseAvailable)
        {
            return;
        }

        await LoginAsync();

        var channels = await _client.GetFromJsonAsync<ChatChannelResponse[]>(
            ApiRoutes.InternalChatChannels);
        Assert.NotNull(channels);
        Assert.Contains(channels, c => c.Code == "global");
        Assert.Contains(channels, c => c.Code == "dept:productos");
        Assert.Contains(channels, c => c.Code == "dept:vehiculos");

        var global = channels.First(c => c.Code == "global");
        using var post = await _client.PostAsJsonAsync(
            ApiRoutes.InternalChatChannelMessages(global.Id),
            new PostChatMessageRequest("Hola desde test de integración", "studio"));
        Assert.Equal(HttpStatusCode.Created, post.StatusCode);
        var created = await post.Content.ReadFromJsonAsync<ChatMessageResponse>();
        Assert.NotNull(created);
        Assert.Equal(global.Id, created.ChannelId);
        Assert.Contains("Hola", created.Body, StringComparison.Ordinal);

        var messages = await _client.GetFromJsonAsync<ChatMessageResponse[]>(
            ApiRoutes.InternalChatChannelMessages(global.Id));
        Assert.NotNull(messages);
        Assert.Contains(messages, m => m.Id == created.Id);

        using var read = await _client.PostAsJsonAsync(
            ApiRoutes.InternalChatChannelRead(global.Id),
            new MarkChatReadRequest());
        Assert.Equal(HttpStatusCode.OK, read.StatusCode);
    }

    private async Task LoginAsync()
    {
        using var response = await _client.PostAsJsonAsync(
            ApiRoutes.InternalLogin,
            new LoginRequest(AdminUserName, AdminPassword));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var payload = await response.Content.ReadFromJsonAsync<LoginResponse>();
        Assert.NotNull(payload);
        _client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", payload.AccessToken);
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
