using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using AAALogistics.Contracts;
using Microsoft.AspNetCore.Mvc.Testing;
using Npgsql;

namespace AAALogistics.Integration.Tests;

public sealed class Gs1HttpApiTests : IAsyncLifetime
{
    private const string AdminUserName = "phase1-admin";
    private const string AdminPassword = "phase1-test-password";

    private readonly Gs1HttpApiFactory _factory = new();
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
    public async Task Barcodes_And_Labels_Http_Roundtrip()
    {
        if (!_databaseAvailable)
        {
            return;
        }

        await LoginAsync();

        using var unitResponse = await _client.PostAsJsonAsync(
            ApiRoutes.InternalUnits,
            new CreateUnitOfMeasureRequest("UN", "Unidad", 0));
        Assert.Equal(HttpStatusCode.Created, unitResponse.StatusCode);
        var unit = await unitResponse.Content.ReadFromJsonAsync<JsonElement>();
        var unitId = unit.GetProperty("id").GetGuid();

        using var materialResponse = await _client.PostAsJsonAsync(
            ApiRoutes.InternalMaterials,
            new CreateMaterialRequest(
                "SKU-HTTP-GS1",
                "Material HTTP GS1",
                unitId,
                0m,
                "EUR",
                ExternalId: null));
        Assert.Equal(HttpStatusCode.Created, materialResponse.StatusCode);
        var material = await materialResponse.Content.ReadFromJsonAsync<JsonElement>();
        var materialId = material.GetProperty("id").GetGuid();

        using var createBarcode = await _client.PostAsJsonAsync(
            ApiRoutes.InternalMaterialBarcodes(materialId),
            new CreateMaterialBarcodeRequest("9780306406157", 12));
        Assert.Equal(HttpStatusCode.Created, createBarcode.StatusCode);
        var created = await createBarcode.Content.ReadFromJsonAsync<MaterialBarcodeResponse>();
        Assert.NotNull(created);
        Assert.Equal(materialId, created.MaterialId);
        Assert.Equal(12, created.PackQuantity);
        Assert.False(string.IsNullOrWhiteSpace(created.NormalizedValue));

        var listed = await _client.GetFromJsonAsync<MaterialBarcodeResponse[]>(
            ApiRoutes.InternalMaterialBarcodes(materialId));
        Assert.NotNull(listed);
        Assert.Contains(listed, row => row.Id == created.Id);

        using var labels = await _client.GetAsync(
            $"{ApiRoutes.InternalLabelsPng}?format=ean13&value=9780306406157");
        Assert.Equal(HttpStatusCode.OK, labels.StatusCode);
        Assert.Equal("image/png", labels.Content.Headers.ContentType?.MediaType);
        var png = await labels.Content.ReadAsByteArrayAsync();
        Assert.True(png.Length > 100);
        Assert.Equal(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 }, png.Take(8).ToArray());

        using var siteAlmacen = await _client.PostAsJsonAsync(
            ApiRoutes.InternalWarehouses,
            new CreateWarehouseRequest("WH-ALM", "Almacén productos", "Almacen"));
        Assert.Equal(HttpStatusCode.Created, siteAlmacen.StatusCode);
        using var siteCampa = await _client.PostAsJsonAsync(
            ApiRoutes.InternalWarehouses,
            new CreateWarehouseRequest("WH-CMP", "Campa vehículos", "Campa"));
        Assert.Equal(HttpStatusCode.Created, siteCampa.StatusCode);

        var filtered = await _client.GetFromJsonAsync<JsonElement[]>(
            $"{ApiRoutes.InternalWarehouses}?siteKind=Almacen");
        Assert.NotNull(filtered);
        Assert.Contains(filtered, row => row.GetProperty("code").GetString() == "WH-ALM");
        Assert.DoesNotContain(filtered, row => row.GetProperty("code").GetString() == "WH-CMP");

        using var deleteBarcode = await _client.DeleteAsync(
            ApiRoutes.InternalMaterialBarcode(materialId, created.Id));
        Assert.Equal(HttpStatusCode.OK, deleteBarcode.StatusCode);

        var afterDelete = await _client.GetFromJsonAsync<MaterialBarcodeResponse[]>(
            ApiRoutes.InternalMaterialBarcodes(materialId));
        Assert.NotNull(afterDelete);
        Assert.DoesNotContain(afterDelete, row => row.Id == created.Id);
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

    private sealed class Gs1HttpApiFactory : WebApplicationFactory<Program>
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

        public Gs1HttpApiFactory()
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
