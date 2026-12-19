using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AAALogistics.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class MasterLifecycleTombstone : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "deleted_at_utc",
                table: "warehouses",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "is_active",
                table: "warehouses",
                type: "boolean",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "deleted_at_utc",
                table: "location_nodes",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "ix_warehouses_deleted_at_utc",
                table: "warehouses",
                column: "deleted_at_utc");

            migrationBuilder.CreateIndex(
                name: "ix_location_nodes_deleted_at_utc",
                table: "location_nodes",
                column: "deleted_at_utc");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ix_warehouses_deleted_at_utc",
                table: "warehouses");

            migrationBuilder.DropIndex(
                name: "ix_location_nodes_deleted_at_utc",
                table: "location_nodes");

            migrationBuilder.DropColumn(
                name: "deleted_at_utc",
                table: "warehouses");

            migrationBuilder.DropColumn(
                name: "is_active",
                table: "warehouses");

            migrationBuilder.DropColumn(
                name: "deleted_at_utc",
                table: "location_nodes");
        }
    }
}
