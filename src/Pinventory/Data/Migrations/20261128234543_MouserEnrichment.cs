using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Pinventory.Data.Migrations
{
    /// <inheritdoc />
    public partial class MouserEnrichment : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "DatasheetFile",
                table: "PartVariants",
                type: "TEXT",
                maxLength: 300,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ImageFile",
                table: "PartVariants",
                type: "TEXT",
                maxLength: 300,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Mouser_Category",
                table: "PartVariants",
                type: "TEXT",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "Mouser_CheckedAt",
                table: "PartVariants",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Mouser_Compliance",
                table: "PartVariants",
                type: "TEXT",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Mouser_CountryOfOrigin",
                table: "PartVariants",
                type: "TEXT",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Mouser_Currency",
                table: "PartVariants",
                type: "TEXT",
                maxLength: 10,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Mouser_ImageUrl",
                table: "PartVariants",
                type: "TEXT",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "Mouser_InStock",
                table: "PartVariants",
                type: "INTEGER",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Mouser_LeadTime",
                table: "PartVariants",
                type: "TEXT",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Mouser_LifecycleStatus",
                table: "PartVariants",
                type: "TEXT",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "Mouser_MinOrderQuantity",
                table: "PartVariants",
                type: "INTEGER",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Mouser_OnOrder",
                table: "PartVariants",
                type: "TEXT",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "Mouser_OrderMultiple",
                table: "PartVariants",
                type: "INTEGER",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Mouser_Packaging",
                table: "PartVariants",
                type: "TEXT",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Mouser_ProductUrl",
                table: "PartVariants",
                type: "TEXT",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Mouser_RohsStatus",
                table: "PartVariants",
                type: "TEXT",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "Mouser_StandardPackQuantity",
                table: "PartVariants",
                type: "INTEGER",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Mouser_SuggestedReplacement",
                table: "PartVariants",
                type: "TEXT",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<double>(
                name: "Mouser_UnitWeightKg",
                table: "PartVariants",
                type: "REAL",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "CategoryMappings",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    MouserCategory = table.Column<string>(type: "TEXT", maxLength: 200, nullable: false, collation: "NOCASE"),
                    CategoryId = table.Column<int>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CategoryMappings", x => x.Id);
                    table.ForeignKey(
                        name: "FK_CategoryMappings_Categories_CategoryId",
                        column: x => x.CategoryId,
                        principalTable: "Categories",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "PriceSnapshots",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    PartVariantId = table.Column<int>(type: "INTEGER", nullable: false),
                    BreakQuantity = table.Column<int>(type: "INTEGER", nullable: false),
                    Price = table.Column<double>(type: "REAL", nullable: false),
                    Currency = table.Column<string>(type: "TEXT", maxLength: 10, nullable: true),
                    CapturedAt = table.Column<DateTime>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PriceSnapshots", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PriceSnapshots_PartVariants_PartVariantId",
                        column: x => x.PartVariantId,
                        principalTable: "PartVariants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_CategoryMappings_CategoryId",
                table: "CategoryMappings",
                column: "CategoryId");

            migrationBuilder.CreateIndex(
                name: "IX_CategoryMappings_MouserCategory",
                table: "CategoryMappings",
                column: "MouserCategory",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PriceSnapshots_PartVariantId_CapturedAt",
                table: "PriceSnapshots",
                columns: new[] { "PartVariantId", "CapturedAt" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "CategoryMappings");

            migrationBuilder.DropTable(
                name: "PriceSnapshots");

            migrationBuilder.DropColumn(
                name: "DatasheetFile",
                table: "PartVariants");

            migrationBuilder.DropColumn(
                name: "ImageFile",
                table: "PartVariants");

            migrationBuilder.DropColumn(
                name: "Mouser_Category",
                table: "PartVariants");

            migrationBuilder.DropColumn(
                name: "Mouser_CheckedAt",
                table: "PartVariants");

            migrationBuilder.DropColumn(
                name: "Mouser_Compliance",
                table: "PartVariants");

            migrationBuilder.DropColumn(
                name: "Mouser_CountryOfOrigin",
                table: "PartVariants");

            migrationBuilder.DropColumn(
                name: "Mouser_Currency",
                table: "PartVariants");

            migrationBuilder.DropColumn(
                name: "Mouser_ImageUrl",
                table: "PartVariants");

            migrationBuilder.DropColumn(
                name: "Mouser_InStock",
                table: "PartVariants");

            migrationBuilder.DropColumn(
                name: "Mouser_LeadTime",
                table: "PartVariants");

            migrationBuilder.DropColumn(
                name: "Mouser_LifecycleStatus",
                table: "PartVariants");

            migrationBuilder.DropColumn(
                name: "Mouser_MinOrderQuantity",
                table: "PartVariants");

            migrationBuilder.DropColumn(
                name: "Mouser_OnOrder",
                table: "PartVariants");

            migrationBuilder.DropColumn(
                name: "Mouser_OrderMultiple",
                table: "PartVariants");

            migrationBuilder.DropColumn(
                name: "Mouser_Packaging",
                table: "PartVariants");

            migrationBuilder.DropColumn(
                name: "Mouser_ProductUrl",
                table: "PartVariants");

            migrationBuilder.DropColumn(
                name: "Mouser_RohsStatus",
                table: "PartVariants");

            migrationBuilder.DropColumn(
                name: "Mouser_StandardPackQuantity",
                table: "PartVariants");

            migrationBuilder.DropColumn(
                name: "Mouser_SuggestedReplacement",
                table: "PartVariants");

            migrationBuilder.DropColumn(
                name: "Mouser_UnitWeightKg",
                table: "PartVariants");
        }
    }
}
