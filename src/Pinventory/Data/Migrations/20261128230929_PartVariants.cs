using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Pinventory.Data.Migrations
{
    /// <inheritdoc />
    public partial class PartVariants : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "PartVariants",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    PartId = table.Column<int>(type: "INTEGER", nullable: false),
                    PackageId = table.Column<int>(type: "INTEGER", nullable: true),
                    Manufacturer = table.Column<string>(type: "TEXT", maxLength: 100, nullable: true),
                    PartNumber = table.Column<string>(type: "TEXT", maxLength: 100, nullable: true),
                    MouserPartNumber = table.Column<string>(type: "TEXT", maxLength: 100, nullable: true),
                    DatasheetUrl = table.Column<string>(type: "TEXT", maxLength: 500, nullable: true),
                    MinQuantity = table.Column<int>(type: "INTEGER", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "TEXT", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PartVariants", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PartVariants_Packages_PackageId",
                        column: x => x.PackageId,
                        principalTable: "Packages",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_PartVariants_Parts_PartId",
                        column: x => x.PartId,
                        principalTable: "Parts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "StockItems",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    PartVariantId = table.Column<int>(type: "INTEGER", nullable: false),
                    StorageLocationId = table.Column<int>(type: "INTEGER", nullable: true),
                    Quantity = table.Column<int>(type: "INTEGER", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "TEXT", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_StockItems", x => x.Id);
                    table.ForeignKey(
                        name: "FK_StockItems_PartVariants_PartVariantId",
                        column: x => x.PartVariantId,
                        principalTable: "PartVariants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_StockItems_StorageLocations_StorageLocationId",
                        column: x => x.StorageLocationId,
                        principalTable: "StorageLocations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                });

            // ---- Daten übernehmen: jedes bisherige Bauteil wird zu Bauteil + Ausführung + Bestand ----
            // Ausführung mit gleicher Id wie das Bauteil; die Mouser-Nr. wird aus den Notizen ("Mouser: …") gelesen.
            migrationBuilder.Sql("""
                INSERT INTO PartVariants (Id, PartId, PackageId, Manufacturer, PartNumber, MouserPartNumber, DatasheetUrl, MinQuantity, CreatedAt, UpdatedAt)
                SELECT Id, Id, PackageId, Manufacturer, PartNumber,
                       CASE WHEN rest IS NULL THEN NULL
                            WHEN instr(rest, char(10)) > 0 THEN trim(substr(rest, 1, instr(rest, char(10)) - 1), ' ' || char(13))
                            ELSE trim(rest, ' ' || char(13)) END,
                       DatasheetUrl, MinQuantity, CreatedAt, UpdatedAt
                FROM (SELECT *, CASE WHEN instr(Notes, 'Mouser: ') > 0 THEN substr(Notes, instr(Notes, 'Mouser: ') + 8) END AS rest FROM Parts);
                """);
            migrationBuilder.Sql("""
                INSERT INTO StockItems (PartVariantId, StorageLocationId, Quantity, CreatedAt, UpdatedAt)
                SELECT Id, StorageLocationId, Quantity, CreatedAt, UpdatedAt FROM Parts
                WHERE Quantity > 0 OR StorageLocationId IS NOT NULL;
                """);

            // Die Mouser-Zeile aus den Notizen entfernen – sie steht jetzt in der Ausführung.
            migrationBuilder.Sql("""
                UPDATE Parts SET Notes = NULL
                WHERE Notes LIKE 'Mouser: %' AND instr(Notes, char(10)) = 0;
                """);
            migrationBuilder.Sql("""
                UPDATE Parts SET Notes = rtrim(substr(Notes, 1, instr(Notes, char(10) || 'Mouser: ') - 1), char(13))
                WHERE instr(Notes, char(10) || 'Mouser: ') > 0
                  AND instr(substr(Notes, instr(Notes, char(10) || 'Mouser: ') + 1), char(10)) = 0;
                """);

            // Bisher gab es dasselbe Bauteil mehrfach (je Lagerort bzw. Bauform eine Zeile).
            // Gleicher Name und Wert → ein Bauteil (das älteste), dessen Ausführungen alles bündeln.
            migrationBuilder.Sql("""
                UPDATE PartVariants SET PartId = (
                    SELECT MIN(p2.Id) FROM Parts p1 JOIN Parts p2
                      ON lower(p2.Name) = lower(p1.Name) AND lower(ifnull(p2.Value, '')) = lower(ifnull(p1.Value, ''))
                    WHERE p1.Id = PartVariants.PartId);
                """);
            migrationBuilder.Sql("""
                UPDATE OR IGNORE PartAttributeValues SET PartId = (
                    SELECT MIN(p2.Id) FROM Parts p1 JOIN Parts p2
                      ON lower(p2.Name) = lower(p1.Name) AND lower(ifnull(p2.Value, '')) = lower(ifnull(p1.Value, ''))
                    WHERE p1.Id = PartAttributeValues.PartId);
                """);
            // Notizen, Beschreibung und Kategorie der zusammengelegten Bauteile beim verbleibenden Bauteil erhalten.
            migrationBuilder.Sql("""
                UPDATE Parts SET
                    Notes = (SELECT group_concat(p2.Notes, char(10)) FROM Parts p2
                             WHERE lower(p2.Name) = lower(Parts.Name) AND lower(ifnull(p2.Value, '')) = lower(ifnull(Parts.Value, ''))
                               AND p2.Notes IS NOT NULL),
                    Description = ifnull(Description, (SELECT p2.Description FROM Parts p2
                             WHERE lower(p2.Name) = lower(Parts.Name) AND lower(ifnull(p2.Value, '')) = lower(ifnull(Parts.Value, ''))
                               AND p2.Description IS NOT NULL ORDER BY p2.Id LIMIT 1)),
                    CategoryId = ifnull(CategoryId, (SELECT p2.CategoryId FROM Parts p2
                             WHERE lower(p2.Name) = lower(Parts.Name) AND lower(ifnull(p2.Value, '')) = lower(ifnull(Parts.Value, ''))
                               AND p2.CategoryId IS NOT NULL ORDER BY p2.Id LIMIT 1))
                WHERE Id IN (SELECT MIN(Id) FROM Parts GROUP BY lower(Name), lower(ifnull(Value, '')));
                """);

            // Ausführungen zusammenlegen wie die App es beim Einlagern tut: gleiche Bauform und gleiche Teilenummer –
            // eine Ausführung ohne Teilenummer gehört zur ersten Ausführung derselben Bauform.
            migrationBuilder.Sql("""
                CREATE TEMP TABLE VariantMap AS
                SELECT v1.Id AS Id,
                       CASE WHEN ifnull(v1.PartNumber, '') = ''
                            THEN (SELECT MIN(v2.Id) FROM PartVariants v2 WHERE v2.PartId = v1.PartId AND v2.PackageId IS v1.PackageId)
                            ELSE (SELECT MIN(v2.Id) FROM PartVariants v2 WHERE v2.PartId = v1.PartId AND v2.PackageId IS v1.PackageId
                                    AND lower(ifnull(v2.PartNumber, '')) = lower(v1.PartNumber)) END AS Target
                FROM PartVariants v1;
                """);
            migrationBuilder.Sql("""
                UPDATE PartVariants SET
                    MinQuantity = (SELECT MAX(v.MinQuantity) FROM PartVariants v JOIN VariantMap m ON m.Id = v.Id WHERE m.Target = PartVariants.Id),
                    Manufacturer = ifnull(Manufacturer, (SELECT v.Manufacturer FROM PartVariants v JOIN VariantMap m ON m.Id = v.Id
                                   WHERE m.Target = PartVariants.Id AND v.Manufacturer IS NOT NULL LIMIT 1)),
                    MouserPartNumber = ifnull(MouserPartNumber, (SELECT v.MouserPartNumber FROM PartVariants v JOIN VariantMap m ON m.Id = v.Id
                                   WHERE m.Target = PartVariants.Id AND v.MouserPartNumber IS NOT NULL LIMIT 1)),
                    DatasheetUrl = ifnull(DatasheetUrl, (SELECT v.DatasheetUrl FROM PartVariants v JOIN VariantMap m ON m.Id = v.Id
                                   WHERE m.Target = PartVariants.Id AND v.DatasheetUrl IS NOT NULL LIMIT 1))
                WHERE Id IN (SELECT Target FROM VariantMap);
                """);
            migrationBuilder.Sql("""
                UPDATE StockItems SET PartVariantId = (SELECT Target FROM VariantMap WHERE VariantMap.Id = StockItems.PartVariantId);
                """);
            migrationBuilder.Sql("""
                DELETE FROM PartVariants WHERE Id IN (SELECT Id FROM VariantMap WHERE Target <> Id);
                """);
            migrationBuilder.Sql("DROP TABLE temp.VariantMap;");
            // Gleicher Lagerort bei derselben Ausführung → Mengen zusammenzählen.
            migrationBuilder.Sql("""
                UPDATE StockItems SET Quantity = (
                    SELECT SUM(s2.Quantity) FROM StockItems s2
                    WHERE s2.PartVariantId = StockItems.PartVariantId AND s2.StorageLocationId IS StockItems.StorageLocationId)
                WHERE Id = (SELECT MIN(s3.Id) FROM StockItems s3
                            WHERE s3.PartVariantId = StockItems.PartVariantId AND s3.StorageLocationId IS StockItems.StorageLocationId);
                """);
            migrationBuilder.Sql("""
                DELETE FROM StockItems WHERE EXISTS (
                    SELECT 1 FROM StockItems s2
                    WHERE s2.PartVariantId = StockItems.PartVariantId AND s2.StorageLocationId IS StockItems.StorageLocationId
                      AND s2.Id < StockItems.Id);
                """);
            migrationBuilder.Sql("""
                DELETE FROM Parts WHERE Id NOT IN (SELECT PartId FROM PartVariants)
                  AND Id NOT IN (SELECT MIN(Id) FROM Parts GROUP BY lower(Name), lower(ifnull(Value, '')));
                """);
            migrationBuilder.DropForeignKey(
                name: "FK_Parts_Packages_PackageId",
                table: "Parts");

            migrationBuilder.DropForeignKey(
                name: "FK_Parts_StorageLocations_StorageLocationId",
                table: "Parts");

            migrationBuilder.DropIndex(
                name: "IX_Parts_PackageId",
                table: "Parts");

            migrationBuilder.DropIndex(
                name: "IX_Parts_StorageLocationId",
                table: "Parts");

            migrationBuilder.DropColumn(
                name: "DatasheetUrl",
                table: "Parts");

            migrationBuilder.DropColumn(
                name: "Manufacturer",
                table: "Parts");

            migrationBuilder.DropColumn(
                name: "MinQuantity",
                table: "Parts");

            migrationBuilder.DropColumn(
                name: "PackageId",
                table: "Parts");

            migrationBuilder.DropColumn(
                name: "PartNumber",
                table: "Parts");

            migrationBuilder.DropColumn(
                name: "Quantity",
                table: "Parts");

            migrationBuilder.DropColumn(
                name: "StorageLocationId",
                table: "Parts");

            migrationBuilder.CreateIndex(
                name: "IX_PartVariants_PackageId",
                table: "PartVariants",
                column: "PackageId");

            migrationBuilder.CreateIndex(
                name: "IX_PartVariants_PartId_PackageId",
                table: "PartVariants",
                columns: new[] { "PartId", "PackageId" });

            migrationBuilder.CreateIndex(
                name: "IX_PartVariants_PartNumber",
                table: "PartVariants",
                column: "PartNumber");

            migrationBuilder.CreateIndex(
                name: "IX_StockItems_PartVariantId_StorageLocationId",
                table: "StockItems",
                columns: new[] { "PartVariantId", "StorageLocationId" });

            migrationBuilder.CreateIndex(
                name: "IX_StockItems_StorageLocationId",
                table: "StockItems",
                column: "StorageLocationId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {

            migrationBuilder.AddColumn<string>(
                name: "DatasheetUrl",
                table: "Parts",
                type: "TEXT",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Manufacturer",
                table: "Parts",
                type: "TEXT",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "MinQuantity",
                table: "Parts",
                type: "INTEGER",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "PackageId",
                table: "Parts",
                type: "INTEGER",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "PartNumber",
                table: "Parts",
                type: "TEXT",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "Quantity",
                table: "Parts",
                type: "INTEGER",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "StorageLocationId",
                table: "Parts",
                type: "INTEGER",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Parts_PackageId",
                table: "Parts",
                column: "PackageId");

            migrationBuilder.CreateIndex(
                name: "IX_Parts_StorageLocationId",
                table: "Parts",
                column: "StorageLocationId");

            // Erste Ausführung je Bauteil und Summe des Bestands zurückschreiben (weitere Bauformen gehen verloren).
            migrationBuilder.Sql("""
                UPDATE Parts SET
                    PackageId = (SELECT PackageId FROM PartVariants v WHERE v.PartId = Parts.Id ORDER BY v.Id LIMIT 1),
                    Manufacturer = (SELECT Manufacturer FROM PartVariants v WHERE v.PartId = Parts.Id ORDER BY v.Id LIMIT 1),
                    PartNumber = (SELECT PartNumber FROM PartVariants v WHERE v.PartId = Parts.Id ORDER BY v.Id LIMIT 1),
                    DatasheetUrl = (SELECT DatasheetUrl FROM PartVariants v WHERE v.PartId = Parts.Id ORDER BY v.Id LIMIT 1),
                    MinQuantity = ifnull((SELECT MinQuantity FROM PartVariants v WHERE v.PartId = Parts.Id ORDER BY v.Id LIMIT 1), 0),
                    Quantity = ifnull((SELECT SUM(s.Quantity) FROM StockItems s JOIN PartVariants v ON v.Id = s.PartVariantId WHERE v.PartId = Parts.Id), 0),
                    StorageLocationId = (SELECT s.StorageLocationId FROM StockItems s JOIN PartVariants v ON v.Id = s.PartVariantId
                                         WHERE v.PartId = Parts.Id ORDER BY s.Quantity DESC LIMIT 1);
                """);

            migrationBuilder.DropTable(
                name: "StockItems");

            migrationBuilder.DropTable(
                name: "PartVariants");
            migrationBuilder.AddForeignKey(
                name: "FK_Parts_Packages_PackageId",
                table: "Parts",
                column: "PackageId",
                principalTable: "Packages",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);

            migrationBuilder.AddForeignKey(
                name: "FK_Parts_StorageLocations_StorageLocationId",
                table: "Parts",
                column: "StorageLocationId",
                principalTable: "StorageLocations",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);
        }
    }
}
