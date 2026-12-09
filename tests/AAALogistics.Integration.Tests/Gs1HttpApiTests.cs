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
    public async Task Barcodes_And_Labels_Http_Roundtrip()
    {
        DatabaseAvailability.SkipIfUnavailable(_databaseAvailable);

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

        using var sized = await _client.GetAsync(
            $"{ApiRoutes.InternalLabelsPng}?format=ean13&value=9780306406157&width=600&height=200&dpi=203");
        Assert.Equal(HttpStatusCode.OK, sized.StatusCode);
        var sizedPng = await sized.Content.ReadAsByteArrayAsync();
        Assert.True(sizedPng.Length > png.Length);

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

    [SkippableFact]
    public async Task Global_Label_Passport_Trade_Case_Logistics_And_Fit()
    {
        DatabaseAvailability.SkipIfUnavailable(_databaseAvailable);

        await LoginAsync();

        using var unitResponse = await _client.PostAsJsonAsync(
            ApiRoutes.InternalUnits,
            new CreateUnitOfMeasureRequest("KG", "Kilogramo", 3));
        Assert.Equal(HttpStatusCode.Created, unitResponse.StatusCode);
        var unit = await unitResponse.Content.ReadFromJsonAsync<JsonElement>();
        var unitId = unit.GetProperty("id").GetGuid();

        using var materialResponse = await _client.PostAsJsonAsync(
            ApiRoutes.InternalMaterials,
            new CreateMaterialRequest(
                "SKU-GLOBAL-1",
                "Aceite oliva virgen",
                unitId,
                0m,
                "EUR",
                ExternalId: null,
                RequiresLot: true,
                Description: "Aceite de oliva virgen extra",
                CommodityCode: "1509.10",
                CountryOfOrigin: "ES"));
        Assert.Equal(HttpStatusCode.Created, materialResponse.StatusCode);
        var material = await materialResponse.Content.ReadFromJsonAsync<JsonElement>();
        var materialId = material.GetProperty("id").GetGuid();

        using var ean = await _client.PostAsJsonAsync(
            ApiRoutes.InternalMaterialBarcodes(materialId),
            new CreateMaterialBarcodeRequest("9780306406157", 1));
        Assert.Equal(HttpStatusCode.Created, ean.StatusCode);
        using var dun = await _client.PostAsJsonAsync(
            ApiRoutes.InternalMaterialBarcodes(materialId),
            new CreateMaterialBarcodeRequest("09780306406157", 12));
        Assert.Equal(HttpStatusCode.Created, dun.StatusCode);

        using var json = await _client.GetAsync(
            $"{ApiRoutes.InternalMaterialLabelJson(materialId)}?style=passport&widthMm=100&heightMm=150&orientation=portrait");
        Assert.Equal(HttpStatusCode.OK, json.StatusCode);
        var payload = await json.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("passport", payload.GetProperty("style").GetString());
        Assert.True(payload.GetProperty("fields").GetArrayLength() >= 5);
        Assert.Contains(
            payload.GetProperty("symbols").EnumerateArray(),
            s => s.GetProperty("format").GetString() == "ean13");

        using var pngPortrait = await _client.GetAsync(
            $"{ApiRoutes.InternalMaterialLabelPng(materialId)}?style=passport&widthMm=100&heightMm=150&orientation=portrait");
        Assert.Equal(HttpStatusCode.OK, pngPortrait.StatusCode);
        Assert.Equal("image/png", pngPortrait.Content.Headers.ContentType?.MediaType);
        Assert.Equal("passport", pngPortrait.Headers.GetValues("X-Label-Style").Single());
        Assert.Equal("portrait", pngPortrait.Headers.GetValues("X-Label-Orientation").Single());
        var portraitBytes = await pngPortrait.Content.ReadAsByteArrayAsync();
        Assert.True(portraitBytes.Length > 200);
        Assert.Equal(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 }, portraitBytes.Take(8).ToArray());

        using var pngLandscape = await _client.GetAsync(
            $"{ApiRoutes.InternalMaterialLabelPng(materialId)}?style=passport&widthMm=100&heightMm=150&orientation=landscape");
        Assert.Equal(HttpStatusCode.OK, pngLandscape.StatusCode);
        Assert.Equal("landscape", pngLandscape.Headers.GetValues("X-Label-Orientation").Single());

        using var trade = await _client.GetAsync(
            $"{ApiRoutes.InternalMaterialLabelPng(materialId)}?style=tradeItem&widthMm=70&heightMm=40");
        Assert.Equal(HttpStatusCode.OK, trade.StatusCode);

        using var casePack = await _client.GetAsync(
            $"{ApiRoutes.InternalMaterialLabelPng(materialId)}?style=casePack&widthMm=100&heightMm=70");
        Assert.Equal(HttpStatusCode.OK, casePack.StatusCode);

        var sscc = AAALogistics.Domain.Identification.Gs1Identity.NewSscc();
        using var logisticsJson = await _client.GetAsync(
            $"{ApiRoutes.InternalMaterialLabelJson(materialId)}?style=logisticsUnit&widthMm=100&heightMm=150&sscc={sscc}");
        Assert.Equal(HttpStatusCode.OK, logisticsJson.StatusCode);
        var logisticsPayload = await logisticsJson.Content.ReadFromJsonAsync<JsonElement>();
        var symbols = logisticsPayload.GetProperty("symbols").EnumerateArray().ToArray();
        Assert.True(symbols[^1].GetProperty("isSscc").GetBoolean());
        Assert.Equal("code128", symbols[^1].GetProperty("format").GetString());

        using var logisticsPng = await _client.GetAsync(
            $"{ApiRoutes.InternalMaterialLabelPng(materialId)}?style=logisticsUnit&widthMm=100&heightMm=150&sscc={sscc}&orientation=landscape");
        Assert.Equal(HttpStatusCode.OK, logisticsPng.StatusCode);

        using var tooSmall = await _client.GetAsync(
            $"{ApiRoutes.InternalMaterialLabelPng(materialId)}?style=logisticsUnit&widthMm=25&heightMm=20&sscc={sscc}");
        Assert.Equal(HttpStatusCode.UnprocessableEntity, tooSmall.StatusCode);
        var fit = await tooSmall.Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(fit.GetProperty("recommendedWidthMm").GetDouble() > 25);
        Assert.True(fit.GetProperty("recommendedHeightMm").GetDouble() > 20);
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
