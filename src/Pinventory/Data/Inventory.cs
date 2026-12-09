using Microsoft.EntityFrameworkCore;

namespace Pinventory.Data;

/// <summary>Ergebnis der Dublettenprüfung beim Anlegen.</summary>
public enum MatchKind
{
    /// <summary>Bauteil gibt es noch nicht.</summary>
    New,

    /// <summary>Bauteil gibt es schon, aber nicht in dieser Bauform → wird als neue Ausführung angehängt.</summary>
    NewVariant,

    /// <summary>Bauteil in dieser Bauform gibt es schon → Dublette, nur Bestand erhöhen.</summary>
    Duplicate,
}

public record PartMatch(MatchKind Kind, Part? Part, PartVariant? Variant);

/// <summary>Hilfsfunktionen rund um Bauteile, Ausführungen und Bestand.</summary>
public static class Inventory
{
    private static string Key(string? s) => (s ?? "").Trim();

    public static bool SameText(string? a, string? b) =>
        string.Equals(Key(a), Key(b), StringComparison.CurrentCultureIgnoreCase);

    /// <summary>
    /// Sucht ein vorhandenes Bauteil (gleicher Name und Wert) und darin eine passende Ausführung
    /// (gleiche Bauform oder gleiche Hersteller-Teilenummer). <paramref name="parts"/> muss die Ausführungen enthalten.
    /// </summary>
    public static PartMatch Find(IEnumerable<Part> parts, string? name, string? value, int? packageId, string? partNumber)
    {
        if (string.IsNullOrWhiteSpace(name)) return new(MatchKind.New, null, null);

        var part = parts.FirstOrDefault(p => SameText(p.Name, name) && SameText(p.Value, value));
        if (part is null) return new(MatchKind.New, null, null);

        var variant = part.Variants.FirstOrDefault(v => !string.IsNullOrWhiteSpace(partNumber) && SameText(v.PartNumber, partNumber))
                      ?? part.Variants.FirstOrDefault(v => v.PackageId == packageId
                          && (string.IsNullOrWhiteSpace(partNumber) || string.IsNullOrWhiteSpace(v.PartNumber)));
        return variant is null ? new(MatchKind.NewVariant, part, null) : new(MatchKind.Duplicate, part, variant);
    }

    /// <summary>
    /// Bauteilname für einen Mouser-Treffer: ein vorhandenes Bauteil, dessen Name in der Teilenummer steckt
    /// ("74HC165" in "SN74HC165N"), sonst der eingetippte Suchbegriff, wenn er in der Teilenummer steckt, sonst die Teilenummer.
    /// So landen DIP- und SOIC-Ausführung beim selben Bauteil.
    /// </summary>
    public static string SuggestName(IEnumerable<Part> parts, string? typed, string partNumber)
    {
        var existing = parts
            .Where(p => p.Name.Length >= 3 && !p.Name.Contains(' ') && partNumber.Contains(p.Name, StringComparison.OrdinalIgnoreCase))
            .OrderByDescending(p => p.Name.Length)
            .FirstOrDefault();
        if (existing is not null) return existing.Name;

        var t = typed?.Trim();
        if (!string.IsNullOrEmpty(t) && t.Length >= 3 && partNumber.Contains(t, StringComparison.OrdinalIgnoreCase))
            return t.ToUpperInvariant();
        return partNumber;
    }

    /// <summary>Lädt alle Bauteile mit Ausführungen (ohne Bestand) – für Dublettenprüfung und Vorschläge.</summary>
    public static Task<List<Part>> LoadPartsWithVariantsAsync(PinventoryDbContext db) =>
        db.Parts.AsNoTracking().Include(p => p.Variants).ToListAsync();

    /// <summary>
    /// Bucht Menge auf eine Ausführung an einem Lagerort (legt den Bestandseintrag bei Bedarf an) und protokolliert die Buchung.
    /// Positive Mengen sind Zugänge, negative Entnahmen; der Bestand wird nie negativ.
    /// </summary>
    public static async Task<(StockItem Stock, bool Created)> AddStockAsync(PinventoryDbContext db, int variantId, int? locationId, int amount,
        MovementType? type = null, string? note = null)
    {
        var stock = await db.StockItems.FirstOrDefaultAsync(s => s.PartVariantId == variantId && s.StorageLocationId == locationId);
        var created = stock is null;
        if (stock is null)
        {
            stock = new StockItem { PartVariantId = variantId, StorageLocationId = locationId };
            db.StockItems.Add(stock);
        }
        var before = stock.Quantity;
        stock.Quantity = Math.Max(0, stock.Quantity + amount);
        var delta = stock.Quantity - before;
        if (delta != 0)
        {
            db.StockMovements.Add(new StockMovement
            {
                PartVariantId = variantId,
                FromLocationId = delta < 0 ? locationId : null,
                ToLocationId = delta > 0 ? locationId : null,
                Quantity = Math.Abs(delta),
                Type = type ?? (delta > 0 ? MovementType.Zugang : MovementType.Entnahme),
                Note = note,
            });
        }
        await TouchPartOfVariantAsync(db, variantId);
        await db.SaveChangesAsync();
        return (stock, created);
    }

    /// <summary>Setzt den Bestand an einem Lagerort auf die gezählte Menge – die Differenz wird als Korrektur gebucht.</summary>
    public static async Task SetStockAsync(PinventoryDbContext db, int variantId, int? locationId, int quantity)
    {
        var current = await db.StockItems.Where(s => s.PartVariantId == variantId && s.StorageLocationId == locationId)
            .Select(s => s.Quantity).FirstOrDefaultAsync();
        if (quantity < 0 || quantity == current) return;
        await AddStockAsync(db, variantId, locationId, quantity - current, MovementType.Korrektur);
    }

    /// <summary>
    /// Bucht Menge von einem Bestandseintrag an einen anderen Lagerort um. Ein leerer Quell-Eintrag wird entfernt.
    /// Liefert die tatsächlich umgebuchte Menge.
    /// </summary>
    public static async Task<int> TransferAsync(PinventoryDbContext db, int stockId, int? toLocationId, int amount, string? note = null)
    {
        var source = await db.StockItems.FirstOrDefaultAsync(s => s.Id == stockId);
        if (source is null || amount <= 0 || source.StorageLocationId == toLocationId) return 0;
        var moved = Math.Min(amount, source.Quantity);
        if (moved == 0) return 0;

        var target = await db.StockItems.FirstOrDefaultAsync(s => s.PartVariantId == source.PartVariantId && s.StorageLocationId == toLocationId);
        if (target is null)
        {
            target = new StockItem { PartVariantId = source.PartVariantId, StorageLocationId = toLocationId };
            db.StockItems.Add(target);
        }
        target.Quantity += moved;
        source.Quantity -= moved;
        if (source.Quantity == 0) db.StockItems.Remove(source);

        db.StockMovements.Add(new StockMovement
        {
            PartVariantId = source.PartVariantId,
            FromLocationId = source.StorageLocationId,
            ToLocationId = toLocationId,
            Quantity = moved,
            Type = MovementType.Umbuchung,
            Note = note,
        });
        await TouchPartOfVariantAsync(db, source.PartVariantId);
        await db.SaveChangesAsync();
        return moved;
    }

    /// <summary>
    /// Vor dem Löschen von Lagerorten: Deren Bestände wandern je Ausführung in einen einzigen Eintrag "ohne Lagerort".
    /// Sonst entstünden beim Löschen mehrere solcher Einträge für dieselbe Ausführung (die Datenbank setzt den
    /// Lagerort nur auf leer), und Buchungen träfen dann einen beliebigen davon.
    /// </summary>
    public static async Task UnassignLocationsAsync(PinventoryDbContext db, IReadOnlyCollection<int> locationIds)
    {
        var affected = await db.StockItems
            .Where(s => s.StorageLocationId != null && locationIds.Contains(s.StorageLocationId.Value)).ToListAsync();
        if (affected.Count == 0) return;
        var variantIds = affected.Select(s => s.PartVariantId).Distinct().ToList();
        var unassigned = await db.StockItems
            .Where(s => s.StorageLocationId == null && variantIds.Contains(s.PartVariantId)).ToListAsync();

        foreach (var group in affected.Concat(unassigned).GroupBy(s => s.PartVariantId))
        {
            var entries = group.OrderBy(s => s.StorageLocationId is null ? 0 : 1).ThenBy(s => s.Id).ToList();
            var keep = entries[0];
            keep.Quantity = entries.Sum(s => s.Quantity);
            keep.StorageLocationId = null;
            db.StockItems.RemoveRange(entries.Skip(1));
        }
        await db.SaveChangesAsync();
    }

    /// <summary>Setzt "zuletzt geändert" am Bauteil – z.B. nach Bestandsänderungen.</summary>
    public static Task TouchPartOfVariantAsync(PinventoryDbContext db, int variantId) =>
        db.Parts.Where(p => p.Variants.Any(v => v.Id == variantId))
            .ExecuteUpdateAsync(s => s.SetProperty(p => p.UpdatedAt, DateTime.UtcNow));

    /// <summary>Anzeigename aus Name und Wert, z.B. "Widerstand 10kΩ" bzw. "74HC165" (ohne Wert).</summary>
    public static string Title(string? name, string? value) => $"{name} {value}".Trim();

    /// <summary>Kurzbeschreibung einer Ausführung, z.B. "DIP-16 · Texas Instruments SN74HC165N".</summary>
    public static string Describe(PartVariant v, string? packageName)
    {
        var maker = string.Join(" ", new[] { v.Manufacturer, v.PartNumber }.Where(s => !string.IsNullOrWhiteSpace(s)));
        var package = string.IsNullOrWhiteSpace(packageName) ? L("ohne Bauform") : packageName;
        return maker.Length == 0 ? package : $"{package} · {maker}";
    }
}
