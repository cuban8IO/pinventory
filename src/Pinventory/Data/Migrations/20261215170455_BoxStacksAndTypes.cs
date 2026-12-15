using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Pinventory.Data.Migrations
{
    /// <inheritdoc />
    public partial class BoxStacksAndTypes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "BoxTypeId",
                table: "StorageLocations",
                type: "INTEGER",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "Slot",
                table: "StorageLocations",
                type: "INTEGER",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "BoxTypes",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    Name = table.Column<string>(type: "TEXT", maxLength: 100, nullable: false, collation: "NOCASE"),
                    Description = table.Column<string>(type: "TEXT", maxLength: 500, nullable: true),
                    Layout = table.Column<string>(type: "TEXT", maxLength: 4000, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BoxTypes", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_StorageLocations_BoxTypeId",
                table: "StorageLocations",
                column: "BoxTypeId");

            migrationBuilder.CreateIndex(
                name: "IX_BoxTypes_Name",
                table: "BoxTypes",
                column: "Name",
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_StorageLocations_BoxTypes_BoxTypeId",
                table: "StorageLocations",
                column: "BoxTypeId",
                principalTable: "BoxTypes",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_StorageLocations_BoxTypes_BoxTypeId",
                table: "StorageLocations");

            migrationBuilder.DropTable(
                name: "BoxTypes");

            migrationBuilder.DropIndex(
                name: "IX_StorageLocations_BoxTypeId",
                table: "StorageLocations");

            migrationBuilder.DropColumn(
                name: "BoxTypeId",
                table: "StorageLocations");

            migrationBuilder.DropColumn(
                name: "Slot",
                table: "StorageLocations");
        }
    }
}
