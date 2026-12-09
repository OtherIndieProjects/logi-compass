using System.Globalization;
using AAALogistics.Application.Logistics;
using AAALogistics.Infrastructure.Persistence;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace AAALogistics.Integration.Tests;

public sealed class Gs1AuditIntegrationTests : IAsyncLifetime
{
    private readonly Gs1ApiFactory _factory = new();
    private bool _started;
    private bool _databaseAvailable;

    public async Task InitializeAsync()
    {
        try
        {
            await _factory.PrepareDatabaseAsync();
            _ = _factory.CreateClient();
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
            await _factory.DisposeAsync();
        if (_databaseAvailable)
            await _factory.CleanupAsync();
    }

    [SkippableFact]
    public async Task RfScan_Resolves_Gtin_And_Ais_Into_Base_Units()
    {
        DatabaseAvailability.SkipIfUnavailable(_databaseAvailable);

        await using var scope = _factory.Services.CreateAsyncScope();
        var logistics = scope.ServiceProvider.GetRequiredService<ILogisticsService>();
        var industrial = scope.ServiceProvider.GetRequiredService<IIndustrialLogisticsService>();

        var unit = await logistics.CreateUnitOfMeasureAsync(
            new CreateUnitOfMeasureCommand("UN", "Unidad", 0));
        var material = await logistics.CreateMaterialAsync(
            new CreateMaterialCommand(
                "SKU-GS1-1",
                "Producto GS1",
                unit.Id,
                0m,
                "EUR",
                ExternalId: "DUN-CASE"));

        await logistics.AddMaterialBarcodeAsync(
            new AddMaterialBarcodeCommand(
                material.Id,
                "9780306406157",
                12));

        var plain = await industrial.ResolveRfScanAsync("9780306406157");
        Assert.Equal("Barcode", plain.Kind);
        Assert.Equal(material.Id, plain.ResolvedId);
        Assert.Equal("9780306406157", plain.Gtin);
        Assert.Equal("09780306406157", plain.Gtin14);
        Assert.Equal(12, plain.BaseUnits);

        var ai = await industrial.ResolveRfScanAsync("(01)09780306406157(10)LOT-A1(17)251231(37)3");
        Assert.Equal("Barcode", ai.Kind);
        Assert.Equal(material.Id, ai.ResolvedId);
        Assert.Equal("LOT-A1", ai.Lot);
        Assert.Equal(new DateOnly(2025, 12, 31), ai.Expiry);
        Assert.Equal(3m, ai.ScannedQuantity);
        Assert.Equal(36, ai.BaseUnits);
    }

    [SkippableFact]
    public async Task LabelRenderer_Generates_Png_For_Linear_And_Qr()
    {
        DatabaseAvailability.SkipIfUnavailable(_databaseAvailable);

        await using var scope = _factory.Services.CreateAsyncScope();
        var labels = scope.ServiceProvider.GetRequiredService<ILogisticsLabelRenderer>();

        var ean = labels.Render("ean13", "9780306406157");
        var itf = labels.Render("itf14", "09780306406157");
        var code128 = labels.Render("code128", "(01)09780306406157(10)LOT-A1");
        var qr = labels.Render("qr", "https://id.gs1.org/01/09780306406157/10/L1");
        var dataMatrix = labels.Render("datamatrix", "(01)09780306406157(17)251231");

        Assert.True(ean.Length > 100);
        Assert.True(itf.Length > 100);
        Assert.True(code128.Length > 100);
        Assert.True(qr.Length > 100);
        Assert.True(dataMatrix.Length > 100);
        Assert.True(HasPngSignature(ean));
        Assert.True(HasPngSignature(itf));
        Assert.True(HasPngSignature(code128));
        Assert.True(HasPngSignature(qr));
        Assert.True(HasPngSignature(dataMatrix));
    }

    private static bool HasPngSignature(byte[] bytes)
    {
        if (bytes.Length < 8)
            return false;
        var sig = new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 };
        return sig.SequenceEqual(bytes.Take(8));
    }

    private sealed class Gs1ApiFactory : WebApplicationFactory<Program>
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

        public Gs1ApiFactory()
        {
            SetEnvironment(
                "ConnectionStrings__Default",
                $"{BaseConnectionString};Search Path={_schemaName};Pooling=false");
            SetEnvironment("FirstBoot__AdminUserName", "phase1-admin");
            SetEnvironment("FirstBoot__AdminPassword", "phase1-test-password");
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
                await using var command = new NpgsqlCommand($"DROP SCHEMA IF EXISTS {quotedSchema} CASCADE", connection);
                await command.ExecuteNonQueryAsync();
            }
            finally
            {
                foreach (var (name, value) in _originalEnvironment)
                    Environment.SetEnvironmentVariable(name, value);
                if (Directory.Exists(_runtimeDirectory))
                    Directory.Delete(_runtimeDirectory, recursive: true);
            }
        }

        private void SetEnvironment(string name, string value)
        {
            _originalEnvironment[name] = Environment.GetEnvironmentVariable(name);
            Environment.SetEnvironmentVariable(name, value);
        }
    }
}
