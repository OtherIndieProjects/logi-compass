using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AAALogistics.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class MaterialBarcodes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "commodity_code",
                table: "materials",
                type: "character varying(10)",
                maxLength: 10,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "country_of_origin",
                table: "materials",
                type: "character varying(2)",
                maxLength: 2,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "material_barcodes",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    material_id = table.Column<Guid>(type: "uuid", nullable: false),
                    scheme = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    value = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    normalized_value = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    pack_quantity = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_material_barcodes", x => x.id);
                    table.ForeignKey(
                        name: "fk_material_barcodes_materials_material_id",
                        column: x => x.material_id,
                        principalTable: "materials",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ix_material_barcodes_material_id",
                table: "material_barcodes",
                column: "material_id");

            migrationBuilder.CreateIndex(
                name: "ix_material_barcodes_normalized_value",
                table: "material_barcodes",
                column: "normalized_value",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "material_barcodes");

            migrationBuilder.DropColumn(
                name: "commodity_code",
                table: "materials");

            migrationBuilder.DropColumn(
                name: "country_of_origin",
                table: "materials");
        }
    }
}
