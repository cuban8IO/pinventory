using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Pinventory.Data.Migrations
{
    /// <summary>
    /// Führt doppelte Bestandseinträge (gleiche Ausführung, gleicher Lagerort) zu einem zusammen. Solche entstanden vor
    /// allem als mehrere Einträge "ohne Lagerort", wenn Lagerorte mit Bestand gelöscht wurden. Behalten wird jeweils der
    /// älteste Eintrag mit der Summe der Mengen. In SQLite vergleicht <c>IS</c> auch leere Lagerorte als gleich.
    /// </summary>
    public partial class MergeDuplicateStock : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                UPDATE "StockItems"
                SET "Quantity" = (
                    SELECT SUM(d."Quantity") FROM "StockItems" AS d
                    WHERE d."PartVariantId" = "StockItems"."PartVariantId"
                      AND d."StorageLocationId" IS "StockItems"."StorageLocationId")
                WHERE "Id" IN (
                    SELECT MIN("Id") FROM "StockItems"
                    GROUP BY "PartVariantId", "StorageLocationId"
                    HAVING COUNT(*) > 1);
                """);
            migrationBuilder.Sql("""
                DELETE FROM "StockItems"
                WHERE "Id" NOT IN (
                    SELECT MIN("Id") FROM "StockItems"
                    GROUP BY "PartVariantId", "StorageLocationId");
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Zusammengeführte Einträge lassen sich nicht wieder aufteilen.
        }
    }
}
