using System.Globalization;
using AAALogistics.Application.Logistics;
using AAALogistics.Domain.Identification;
using AAALogistics.Domain.Inventory;
using AAALogistics.Domain.Warehouse;
using AAALogistics.Infrastructure.Auditing;
using AAALogistics.Infrastructure.Configuration;
using AAALogistics.Infrastructure.Email;
using AAALogistics.Infrastructure.Persistence;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Npgsql;

namespace AAALogistics.Integration.Tests;

/// <summary>
/// Gate de release: migración MaterialBarcodes sobre BD existente + smoke GS1/almacén.
/// </summary>
public sealed class Gs1ExistingDbAndSmokeTests : IAsyncLifetime
{
    private const string BaseConnectionString =
        "Host=127.0.0.1;Port=5432;Database=aaalogistics;Username=aaa_app;Password=aaa_dev_only_change_me";

    private readonly SmokeApiFactory _factory = new();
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
    public async Task Public_Database_Keeps_Materials_After_MaterialBarcodes_Migration()
    {
        DatabaseAvailability.SkipIfUnavailable(_databaseAvailable);

        await using var connection = new NpgsqlConnection($"{BaseConnectionString};Pooling=false");
        try
        {
            await connection.OpenAsync();
        }
        catch (NpgsqlException exception)
        {
            DatabaseAvailability.RequireOrUnavailable(exception);
            Skip.If(true, "Postgres unavailable");
        }

        var materialsBefore = await ScalarLongAsync(connection, "SELECT COUNT(*) FROM materials");
            var sampleCodes = await LoadSampleCodesAsync(connection, 5);

            var migrationApplied = await ScalarLongAsync(
                connection,
                """
                SELECT COUNT(*) FROM "__EFMigrationsHistory"
                WHERE migration_id = '20261128222913_MaterialBarcodes'
                """) > 0;

            if (!migrationApplied)
            {
                await using var applyFactory = new SmokeApiFactory(usePublicSchema: true);
                _ = applyFactory.CreateClient();
                await applyFactory.DisposeAsync();
            }

            var materialsAfter = await ScalarLongAsync(connection, "SELECT COUNT(*) FROM materials");
            var barcodeTable = await ScalarLongAsync(
                connection,
                """
                SELECT COUNT(*) FROM information_schema.tables
                WHERE table_schema = 'public' AND table_name = 'material_barcodes'
                """);
            var tradeColumns = await ScalarLongAsync(
                connection,
                """
                SELECT COUNT(*) FROM information_schema.columns
                WHERE table_schema = 'public'
                  AND table_name = 'materials'
                  AND column_name IN ('commodity_code', 'country_of_origin')
                """);
            var migrationNow = await ScalarLongAsync(
                connection,
                """
                SELECT COUNT(*) FROM "__EFMigrationsHistory"
                WHERE migration_id = '20261128222913_MaterialBarcodes'
                """);

            Assert.True(migrationNow > 0);
            Assert.Equal(1, barcodeTable);
            Assert.Equal(2, tradeColumns);
            Assert.Equal(materialsBefore, materialsAfter);

            foreach (var code in sampleCodes)
            {
                var stillThere = await ScalarLongAsync(
                    connection,
                    "SELECT COUNT(*) FROM materials WHERE code = @code",
                    ("code", code));
                Assert.Equal(1, stillThere);
            }
    }

    [SkippableFact]
    public async Task Isolated_Schema_Migration_From_SalesQuotes_Preserves_Seeded_Material()
    {
        var schema = string.Create(CultureInfo.InvariantCulture, $"mig_{Guid.CreateVersion7():N}");
        await using var connection = new NpgsqlConnection($"{BaseConnectionString};Pooling=false");
        try
        {
            await connection.OpenAsync();
        }
        catch (NpgsqlException exception)
        {
            DatabaseAvailability.RequireOrUnavailable(exception);
            Skip.If(true, "Postgres unavailable");
        }

        using var qb = new NpgsqlCommandBuilder();
        var quoted = qb.QuoteIdentifier(schema);

        try
        {
            await ExecAsync(connection, $"CREATE SCHEMA {quoted}");
            await ExecAsync(
                connection,
                $"""
                DO $grant$
                BEGIN
                  IF EXISTS (SELECT 1 FROM pg_roles WHERE rolname = 'aaa_owner') THEN
                    EXECUTE 'GRANT USAGE, CREATE ON SCHEMA {quoted} TO aaa_owner';
                  END IF;
                END
                $grant$;
                """);

            var cs = $"{BaseConnectionString};Search Path={schema};Pooling=false";
            await using (var db = CreateDesignDb(cs))
            {
                await AssumeOwnerAsync(db);
                var migrator = db.GetService<IMigrator>();
                await migrator.MigrateAsync("20261121191957_SalesQuotes");
            }

            var unitId = Guid.CreateVersion7();
            var materialId = Guid.CreateVersion7();
            await ExecAsync(
                connection,
                $"""
                SET search_path TO {quoted};
                INSERT INTO units_of_measure (id, code, name, decimal_scale)
                VALUES (@unitId, 'UN', 'Unidad', 0);
                INSERT INTO materials (
                    id, code, display_name, description, unit_id, catalog_price, currency, is_active, requires_lot)
                VALUES (
                    @materialId, 'KEEP-ME', 'Material previo', 'Material previo', @unitId, 0, 'EUR', TRUE, FALSE);
                """,
                ("unitId", unitId),
                ("materialId", materialId));

            await using (var db = CreateDesignDb(cs))
            {
                await AssumeOwnerAsync(db);
                var migrator = db.GetService<IMigrator>();
                await migrator.MigrateAsync();
            }

            var after = await ScalarLongAsync(
                connection,
                $"SET search_path TO {quoted}; SELECT COUNT(*) FROM materials WHERE id = @id AND code = 'KEEP-ME'",
                ("id", materialId));
            var barcodesTable = await ScalarLongAsync(
                connection,
                $"""
                SELECT COUNT(*) FROM information_schema.tables
                WHERE table_schema = '{schema}' AND table_name = 'material_barcodes'
                """);
            var tradeColumns = await ScalarLongAsync(
                connection,
                $"""
                SELECT COUNT(*) FROM information_schema.columns
                WHERE table_schema = '{schema}'
                  AND table_name = 'materials'
                  AND column_name IN ('commodity_code', 'country_of_origin')
                """);

            Assert.Equal(1, after);
            Assert.Equal(1, barcodesTable);
            Assert.Equal(2, tradeColumns);
        }
        finally
        {
            try
            {
                await ExecAsync(connection, $"DROP SCHEMA IF EXISTS {quoted} CASCADE");
            }
            catch (NpgsqlException)
            {
                // ignore cleanup failures
            }
        }
    }

    [SkippableFact]
    public async Task Smoke_Gs1_Scan_Labels_And_Almacen_Park_Move_Unpark()
    {
        DatabaseAvailability.SkipIfUnavailable(_databaseAvailable);

        await using var scope = _factory.Services.CreateAsyncScope();
        var logistics = scope.ServiceProvider.GetRequiredService<ILogisticsService>();
        var extended = scope.ServiceProvider.GetRequiredService<IExtendedLogisticsService>();
        var industrial = scope.ServiceProvider.GetRequiredService<IIndustrialLogisticsService>();
        var labels = scope.ServiceProvider.GetRequiredService<ILogisticsLabelRenderer>();

        var unit = await logistics.CreateUnitOfMeasureAsync(new CreateUnitOfMeasureCommand("UN", "Unidad", 0));
        var material = await logistics.CreateMaterialAsync(
            new CreateMaterialCommand("SKU-SMOKE", "Smoke GS1", unit.Id, 0m, "EUR", null));
        await logistics.AddMaterialBarcodeAsync(new AddMaterialBarcodeCommand(material.Id, "9780306406157", 1));

        var dunBody = "1123456789012";
        var dun = dunBody + Gs1Identity.ComputeCheckDigit(dunBody);
        await logistics.AddMaterialBarcodeAsync(new AddMaterialBarcodeCommand(material.Id, dun, 12));

        var eanScan = await industrial.ResolveRfScanAsync("9780306406157");
        Assert.Equal("Barcode", eanScan.Kind);
        Assert.Equal(material.Id, eanScan.ResolvedId);

        var dunScan = await industrial.ResolveRfScanAsync(dun);
        Assert.Equal("Barcode", dunScan.Kind);
        Assert.Equal(material.Id, dunScan.ResolvedId);
        Assert.Equal(12, dunScan.BaseUnits);

        var aiScan = await industrial.ResolveRfScanAsync("(01)09780306406157(10)LOT-S1(17)251231(37)2");
        Assert.Equal("LOT-S1", aiScan.Lot);
        Assert.Equal(new DateOnly(2025, 12, 31), aiScan.Expiry);
        Assert.Equal(2m, aiScan.ScannedQuantity);
        Assert.Equal(2, aiScan.BaseUnits);

        var sscc = Gs1Identity.NewSscc();
        var ssccScan = await industrial.ResolveRfScanAsync(sscc);
        Assert.Equal("SSCC", ssccScan.Kind);
        Assert.NotEqual(material.Id, ssccScan.ResolvedId ?? Guid.Empty);

        foreach (var (format, value) in new[]
                 {
                     ("ean13", "9780306406157"),
                     ("itf14", dun),
                     ("code128", "(01)09780306406157(10)LOT-S1"),
                     ("qr", "https://id.gs1.org/01/09780306406157/10/LOT-S1"),
                     ("datamatrix", "(01)09780306406157(17)251231"),
                 })
        {
            var png = labels.Render(format, value);
            Assert.True(png.Length > 100);
            Assert.Equal(137, png[0]);
            Assert.Equal(80, png[1]);
            Assert.Equal(78, png[2]);
            Assert.Equal(71, png[3]);
        }

        var warehouse = await logistics.CreateWarehouseAsync(
            new CreateWarehouseCommand("SMOKEALM", "Almacen Smoke", "Almacen"));
        Assert.Equal("Almacen", warehouse.SiteKind);

        var locations = await extended.ListLocationsAsync(warehouse.Id);
        var root = locations.Single(l => string.Equals(l.Kind, "Root", StringComparison.OrdinalIgnoreCase));
        var row = await extended.CreateLocationAsync(
            new CreateLocationNodeCommand(warehouse.Id, "R001", "Fila 1", LocationNodeKind.Row, root.Id));
        var posA = await extended.CreateLocationAsync(
            new CreateLocationNodeCommand(warehouse.Id, "R001-P001", "Fila 1 Puesto 1", LocationNodeKind.Position, row.Id));
        var posB = await extended.CreateLocationAsync(
            new CreateLocationNodeCommand(warehouse.Id, "R001-P002", "Fila 1 Puesto 2", LocationNodeKind.Position, row.Id));

        await logistics.PostAdjustmentAsync(
            new PostAdjustmentCommand(
                "smoke-open",
                material.Id,
                warehouse.Id,
                2m,
                StockMovementType.Opening,
                "productos"));
        await logistics.PostLocationTransferAsync(
            new PostLocationTransferCommand(
                "smoke-park",
                material.Id,
                warehouse.Id,
                root.Id,
                posA.Id,
                1m,
                "productos:{\"b\":\"9780306406157\",\"r\":1,\"p\":1}"));

        var stockAfterPark = await logistics.GetStockAsync();
        Assert.Contains(
            stockAfterPark,
            s => s.MaterialId == material.Id && s.LocationId == posA.Id && s.Quantity >= 1m);

        await logistics.PostLocationTransferAsync(
            new PostLocationTransferCommand(
                "smoke-move",
                material.Id,
                warehouse.Id,
                posA.Id,
                posB.Id,
                1m,
                "productos-mover"));

        var stockAfterMove = await logistics.GetStockAsync();
        Assert.Contains(
            stockAfterMove,
            s => s.MaterialId == material.Id && s.LocationId == posB.Id && s.Quantity >= 1m);

        await logistics.PostLocationTransferAsync(
            new PostLocationTransferCommand(
                "smoke-unpark",
                material.Id,
                warehouse.Id,
                posB.Id,
                root.Id,
                1m,
                "productos-unpark:{\"b\":\"9780306406157\",\"r\":1,\"p\":2}"));

        var stockAfterUnpark = await logistics.GetStockAsync();
        Assert.DoesNotContain(
            stockAfterUnpark,
            s => s.MaterialId == material.Id && s.LocationId == posB.Id && s.Quantity > 0);
    }

    private static ApplicationDbContext CreateDesignDb(string connectionString)
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseNpgsql(connectionString)
            .UseSnakeCaseNamingConvention()
            .Options;
        var request = new DesignRequestContext();
        var clock = new SystemClock();
        var keyPath = Path.Combine(
            Path.GetTempPath(),
            "aaa-logistics-gs1-mig",
            Guid.CreateVersion7().ToString("N"),
            "pii-master.key");
        Directory.CreateDirectory(Path.GetDirectoryName(keyPath)!);
        var encryption = new PersonDataEncryptionService(
            new PiiMasterKeyProvider(
                Options.Create(new AuditOptions { PiiMasterKeyPath = keyPath })),
            clock);
        var audit = new AuditChainService(encryption, request, clock);
        return new ApplicationDbContext(options, audit, request);
    }

    private static async Task AssumeOwnerAsync(ApplicationDbContext db)
    {
        var connection = db.Database.GetDbConnection();
        if (connection.State != System.Data.ConnectionState.Open)
            await connection.OpenAsync();
        await using var probe = connection.CreateCommand();
        probe.CommandText =
            """
            SELECT EXISTS (SELECT 1 FROM pg_roles WHERE rolname = 'aaa_owner')
               AND pg_has_role(current_user, 'aaa_owner', 'MEMBER')
            """;
        var canAssume = await probe.ExecuteScalarAsync() is true;
        if (!canAssume)
            return;
        await using var setRole = connection.CreateCommand();
        setRole.CommandText = "SET ROLE aaa_owner";
        await setRole.ExecuteNonQueryAsync();

        var searchPath = new NpgsqlConnectionStringBuilder(connection.ConnectionString).SearchPath;
        var firstSchema = string.IsNullOrWhiteSpace(searchPath)
            ? "public"
            : searchPath.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)[0];
        await using var restore = connection.CreateCommand();
        restore.CommandText = "SELECT set_config('search_path', $1, false)";
        var parameter = restore.CreateParameter();
        parameter.Value = firstSchema;
        restore.Parameters.Add(parameter);
        await restore.ExecuteNonQueryAsync();
    }

    private static async Task<long> ScalarLongAsync(
        NpgsqlConnection connection,
        string sql,
        params (string Name, object Value)[] parameters)
    {
        await using var command = new NpgsqlCommand(sql, connection);
        foreach (var (name, value) in parameters)
            command.Parameters.AddWithValue(name, value);
        var result = await command.ExecuteScalarAsync();
        return Convert.ToInt64(result, CultureInfo.InvariantCulture);
    }

    private static async Task ExecAsync(
        NpgsqlConnection connection,
        string sql,
        params (string Name, object Value)[] parameters)
    {
        await using var command = new NpgsqlCommand(sql, connection);
        foreach (var (name, value) in parameters)
            command.Parameters.AddWithValue(name, value);
        await command.ExecuteNonQueryAsync();
    }

    private static async Task<List<string>> LoadSampleCodesAsync(NpgsqlConnection connection, int take)
    {
        await using var command = new NpgsqlCommand(
            $"SELECT code FROM materials ORDER BY code LIMIT {take}",
            connection);
        await using var reader = await command.ExecuteReaderAsync();
        var list = new List<string>();
        while (await reader.ReadAsync())
            list.Add(reader.GetString(0));
        return list;
    }

    private sealed class DesignRequestContext : AAALogistics.Application.Logistics.IRequestContext
    {
        public Guid? UserId => null;
        public Guid? CustomerId => null;
        public Guid? CompanyId => null;
        public IReadOnlyCollection<string> Roles => [];
        public string? IpAddress => null;
    }

    private sealed class SmokeApiFactory : WebApplicationFactory<Program>
    {
        private readonly string _schemaName;
        private readonly bool _usePublicSchema;
        private readonly string _runtimeDirectory = Path.Combine(
            Path.GetTempPath(),
            "aaa-logistics-tests",
            Guid.CreateVersion7().ToString("N", CultureInfo.InvariantCulture));
        private readonly Dictionary<string, string?> _originalEnvironment = new(StringComparer.Ordinal);

        public SmokeApiFactory(bool usePublicSchema = false)
        {
            _usePublicSchema = usePublicSchema;
            _schemaName = string.Create(CultureInfo.InvariantCulture, $"integration_{Guid.CreateVersion7():N}");

            var searchPath = _usePublicSchema ? "public" : _schemaName;
            SetEnvironment(
                "ConnectionStrings__Default",
                $"{BaseConnectionString};Search Path={searchPath};Pooling=false");
            SetEnvironment("FirstBoot__AdminUserName", "gs1-smoke-admin");
            SetEnvironment("FirstBoot__AdminPassword", "gs1-smoke-password");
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
            if (_usePublicSchema)
                return;

            await using var connection = new NpgsqlConnection($"{BaseConnectionString};Pooling=false");
            await connection.OpenAsync();
            using var commandBuilder = new NpgsqlCommandBuilder();
            var quotedSchema = commandBuilder.QuoteIdentifier(_schemaName);
            await using var command = new NpgsqlCommand($"CREATE SCHEMA {quotedSchema}", connection);
            await command.ExecuteNonQueryAsync();
            await using var grant = new NpgsqlCommand(
                $"""
                DO $grant$
                BEGIN
                  IF EXISTS (SELECT 1 FROM pg_roles WHERE rolname = 'aaa_owner') THEN
                    EXECUTE 'GRANT USAGE, CREATE ON SCHEMA {quotedSchema} TO aaa_owner';
                  END IF;
                END
                $grant$;
                """,
                connection);
            await grant.ExecuteNonQueryAsync();
        }

        public async Task CleanupAsync()
        {
            try
            {
                if (_usePublicSchema)
                    return;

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
