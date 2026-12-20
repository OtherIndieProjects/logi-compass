using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AAALogistics.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class SectorHandling : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "min_shelf_life_days",
                table: "customers",
                type: "integer",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "cold_excursions",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    sensor_id = table.Column<Guid>(type: "uuid", nullable: false),
                    location_id = table.Column<Guid>(type: "uuid", nullable: false),
                    started_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    ended_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    min_celsius = table.Column<decimal>(type: "numeric", nullable: false),
                    max_celsius = table.Column<decimal>(type: "numeric", nullable: false),
                    status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    disposition = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_cold_excursions", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "cold_readings",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    sensor_id = table.Column<Guid>(type: "uuid", nullable: false),
                    celsius = table.Column<decimal>(type: "numeric(8,2)", precision: 8, scale: 2, nullable: false),
                    humidity = table.Column<decimal>(type: "numeric(8,2)", precision: 8, scale: 2, nullable: true),
                    observed_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_cold_readings", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "item_serials",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    material_id = table.Column<Guid>(type: "uuid", nullable: false),
                    lot_id = table.Column<Guid>(type: "uuid", nullable: true),
                    code = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    created_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_item_serials", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "location_handlings",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    location_id = table.Column<Guid>(type: "uuid", nullable: false),
                    temp_class = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                    setpoint_c = table.Column<decimal>(type: "numeric", nullable: true),
                    tolerance_c = table.Column<decimal>(type: "numeric", nullable: true),
                    max_dwell_minutes = table.Column<int>(type: "integer", nullable: true),
                    allergen_free = table.Column<bool>(type: "boolean", nullable: false),
                    storage_class = table.Column<string>(type: "character varying(8)", maxLength: 8, nullable: true),
                    max_quantity = table.Column<decimal>(type: "numeric", nullable: true),
                    allowed_conditions = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_location_handlings", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "material_handlings",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    material_id = table.Column<Guid>(type: "uuid", nullable: false),
                    temp_class = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                    min_celsius = table.Column<decimal>(type: "numeric", nullable: true),
                    max_celsius = table.Column<decimal>(type: "numeric", nullable: true),
                    max_minutes_out = table.Column<int>(type: "integer", nullable: true),
                    min_humidity = table.Column<decimal>(type: "numeric", nullable: true),
                    max_humidity = table.Column<decimal>(type: "numeric", nullable: true),
                    allergen_list = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    catch_weight = table.Column<bool>(type: "boolean", nullable: false),
                    requires_serial = table.Column<bool>(type: "boolean", nullable: false),
                    un_number = table.Column<string>(type: "character varying(4)", maxLength: 4, nullable: true),
                    shipping_name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    technical_name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    adr_class = table.Column<string>(type: "text", nullable: true),
                    subsidiary_hazard = table.Column<string>(type: "text", nullable: true),
                    classification_code = table.Column<string>(type: "text", nullable: true),
                    labels = table.Column<string>(type: "text", nullable: true),
                    packing_group = table.Column<string>(type: "text", nullable: true),
                    limited_quantity = table.Column<string>(type: "text", nullable: true),
                    excepted_quantity = table.Column<string>(type: "text", nullable: true),
                    transport_category = table.Column<int>(type: "integer", nullable: true),
                    tunnel_code = table.Column<string>(type: "text", nullable: true),
                    kemler_number = table.Column<string>(type: "text", nullable: true),
                    environmentally_hazardous = table.Column<bool>(type: "boolean", nullable: false),
                    cas_number = table.Column<string>(type: "text", nullable: true),
                    ec_number = table.Column<string>(type: "text", nullable: true),
                    signal_word = table.Column<string>(type: "text", nullable: true),
                    hazard_statements = table.Column<string>(type: "text", nullable: true),
                    precautionary_statements = table.Column<string>(type: "text", nullable: true),
                    pictograms = table.Column<string>(type: "text", nullable: true),
                    storage_class = table.Column<string>(type: "character varying(8)", maxLength: 8, nullable: true),
                    water_hazard_class = table.Column<string>(type: "text", nullable: true),
                    flash_point_c = table.Column<decimal>(type: "numeric", nullable: true),
                    physical_state = table.Column<string>(type: "text", nullable: true),
                    sds_reference = table.Column<string>(type: "text", nullable: true),
                    sds_revision = table.Column<DateOnly>(type: "date", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_material_handlings", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "sensor_watches",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    device_id = table.Column<Guid>(type: "uuid", nullable: false),
                    location_id = table.Column<Guid>(type: "uuid", nullable: false),
                    silent_after_minutes = table.Column<int>(type: "integer", nullable: false),
                    calibrated_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    last_reading_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    created_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_sensor_watches", x => x.id);
                });

            migrationBuilder.CreateIndex(
                name: "ix_cold_excursions_status",
                table: "cold_excursions",
                column: "status");

            migrationBuilder.CreateIndex(
                name: "ix_cold_readings_observed_utc",
                table: "cold_readings",
                column: "observed_utc");

            migrationBuilder.CreateIndex(
                name: "ix_item_serials_material_id_code",
                table: "item_serials",
                columns: new[] { "material_id", "code" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_location_handlings_location_id",
                table: "location_handlings",
                column: "location_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_material_handlings_material_id",
                table: "material_handlings",
                column: "material_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_sensor_watches_device_id_location_id",
                table: "sensor_watches",
                columns: new[] { "device_id", "location_id" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "cold_excursions");

            migrationBuilder.DropTable(
                name: "cold_readings");

            migrationBuilder.DropTable(
                name: "item_serials");

            migrationBuilder.DropTable(
                name: "location_handlings");

            migrationBuilder.DropTable(
                name: "material_handlings");

            migrationBuilder.DropTable(
                name: "sensor_watches");

            migrationBuilder.DropColumn(
                name: "min_shelf_life_days",
                table: "customers");
        }
    }
}
