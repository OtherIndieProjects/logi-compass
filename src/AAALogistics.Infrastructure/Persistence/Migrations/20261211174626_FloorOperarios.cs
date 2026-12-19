using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AAALogistics.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class FloorOperarios : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "department",
                table: "warehouses",
                type: "character varying(20)",
                maxLength: 20,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "short_reason",
                table: "prep_pick_lines",
                type: "character varying(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "preferred_supplier_id",
                table: "materials",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "supplier_item_code",
                table: "materials",
                type: "character varying(80)",
                maxLength: 80,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "supplier_lot_code",
                table: "materials",
                type: "character varying(40)",
                maxLength: 40,
                nullable: true);

            migrationBuilder.AddColumn<DateOnly>(
                name: "best_before",
                table: "lots",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<DateOnly>(
                name: "production_date",
                table: "lots",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "gross_weight_kg",
                table: "handling_units",
                type: "numeric(10,3)",
                precision: 10,
                scale: 3,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "height_cm",
                table: "handling_units",
                type: "numeric(10,2)",
                precision: 10,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "length_cm",
                table: "handling_units",
                type: "numeric(10,2)",
                precision: 10,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "width_cm",
                table: "handling_units",
                type: "numeric(10,2)",
                precision: 10,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "carrier_id",
                table: "goods_receipts",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "gs1extra",
                table: "goods_receipt_lines",
                type: "character varying(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "serial_observed",
                table: "goods_receipt_lines",
                type: "character varying(40)",
                maxLength: 40,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "supplier_lot_observed",
                table: "goods_receipt_lines",
                type: "character varying(40)",
                maxLength: 40,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "temperature_c",
                table: "goods_receipt_lines",
                type: "numeric(8,2)",
                precision: 8,
                scale: 2,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "floor_attributes",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    document_type = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    document_id = table.Column<Guid>(type: "uuid", nullable: false),
                    code = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    value = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_floor_attributes", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "floor_presence",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    department = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    client_app = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    plant_id = table.Column<Guid>(type: "uuid", nullable: true),
                    seen_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_floor_presence", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "inbound_arrivals",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    warehouse_id = table.Column<Guid>(type: "uuid", nullable: false),
                    carrier_id = table.Column<Guid>(type: "uuid", nullable: true),
                    purchase_order_id = table.Column<Guid>(type: "uuid", nullable: true),
                    expected_date = table.Column<DateOnly>(type: "date", nullable: false),
                    note = table.Column<string>(type: "character varying(400)", maxLength: 400, nullable: true),
                    status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    created_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_inbound_arrivals", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "inspection_results",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    characteristic_id = table.Column<Guid>(type: "uuid", nullable: false),
                    lot_id = table.Column<Guid>(type: "uuid", nullable: true),
                    passed = table.Column<bool>(type: "boolean", nullable: false),
                    note = table.Column<string>(type: "character varying(400)", maxLength: 400, nullable: true),
                    created_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_inspection_results", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "production_confirmations",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    production_order_id = table.Column<Guid>(type: "uuid", nullable: false),
                    good_quantity = table.Column<decimal>(type: "numeric(18,6)", precision: 18, scale: 6, nullable: false),
                    scrap_quantity = table.Column<decimal>(type: "numeric(18,6)", precision: 18, scale: 6, nullable: false),
                    lot_code = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: true),
                    expiry = table.Column<DateOnly>(type: "date", nullable: true),
                    output_location_id = table.Column<Guid>(type: "uuid", nullable: true),
                    setup_minutes = table.Column<decimal>(type: "numeric", nullable: true),
                    run_minutes = table.Column<decimal>(type: "numeric", nullable: true),
                    created_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    component_location_id = table.Column<Guid>(type: "uuid", nullable: true),
                    component_lot_code = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_production_confirmations", x => x.id);
                });

            migrationBuilder.CreateIndex(
                name: "ix_floor_attributes_document_type_document_id_code",
                table: "floor_attributes",
                columns: new[] { "document_type", "document_id", "code" });

            migrationBuilder.CreateIndex(
                name: "ix_floor_presence_user_id",
                table: "floor_presence",
                column: "user_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_inbound_arrivals_warehouse_id",
                table: "inbound_arrivals",
                column: "warehouse_id");

            migrationBuilder.CreateIndex(
                name: "ix_inspection_results_characteristic_id",
                table: "inspection_results",
                column: "characteristic_id");

            migrationBuilder.CreateIndex(
                name: "ix_production_confirmations_production_order_id",
                table: "production_confirmations",
                column: "production_order_id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "floor_attributes");

            migrationBuilder.DropTable(
                name: "floor_presence");

            migrationBuilder.DropTable(
                name: "inbound_arrivals");

            migrationBuilder.DropTable(
                name: "inspection_results");

            migrationBuilder.DropTable(
                name: "production_confirmations");

            migrationBuilder.DropColumn(
                name: "department",
                table: "warehouses");

            migrationBuilder.DropColumn(
                name: "short_reason",
                table: "prep_pick_lines");

            migrationBuilder.DropColumn(
                name: "preferred_supplier_id",
                table: "materials");

            migrationBuilder.DropColumn(
                name: "supplier_item_code",
                table: "materials");

            migrationBuilder.DropColumn(
                name: "supplier_lot_code",
                table: "materials");

            migrationBuilder.DropColumn(
                name: "best_before",
                table: "lots");

            migrationBuilder.DropColumn(
                name: "production_date",
                table: "lots");

            migrationBuilder.DropColumn(
                name: "gross_weight_kg",
                table: "handling_units");

            migrationBuilder.DropColumn(
                name: "height_cm",
                table: "handling_units");

            migrationBuilder.DropColumn(
                name: "length_cm",
                table: "handling_units");

            migrationBuilder.DropColumn(
                name: "width_cm",
                table: "handling_units");

            migrationBuilder.DropColumn(
                name: "carrier_id",
                table: "goods_receipts");

            migrationBuilder.DropColumn(
                name: "gs1extra",
                table: "goods_receipt_lines");

            migrationBuilder.DropColumn(
                name: "serial_observed",
                table: "goods_receipt_lines");

            migrationBuilder.DropColumn(
                name: "supplier_lot_observed",
                table: "goods_receipt_lines");

            migrationBuilder.DropColumn(
                name: "temperature_c",
                table: "goods_receipt_lines");
        }
    }
}
