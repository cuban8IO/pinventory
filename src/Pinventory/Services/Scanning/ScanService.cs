using Microsoft.EntityFrameworkCore;
using Pinventory.Data;

namespace Pinventory.Services.Scanning;

/// <summary>Ergebnis der Zuordnung eines Etiketts.</summary>
public sealed class ScanMatch
{
    public required ScannedLabel Label { get; init; }

    /// <summary>Vorhandene Ausführung (Teilenummer oder Mouser-Nr. stimmt) – dann wird nur eingelagert.</summary>
    public PartVariant? Variant { get; init; }

    /// <summary>Mouser-Treffer für ein neues Bauteil.</summary>
    public MouserPart? Mouser { get; init; }

    /// <summary>Vorschlag für ein neues Bauteil (Name, Wert, Kategorie, Bauform, Eigenschaften).</summary>
    public string? Name { get; init; }
    public string? Value { get; init; }
    public int? CategoryId { get; init; }
    public int? PackageId { get; init; }
    public Dictionary<int, string> Attributes { get; init; } = [];
    public string? Error { get; init; }

    public bool IsKnown => Variant is not null;
    public bool CanCreate => Variant is null && (Mouser is not null || !string.IsNullOrWhiteSpace(Label.PartNumber));
}

public sealed record ScanStockResult(int PartId, int VariantId, int StockId, bool StockCreated, string Title, string? Package, int Quantity,
    int Total, bool Created);

/// <summary>Ordnet gescannte Tütenetiketten Bauteilen zu und lagert sie ein.</summary>
public sealed class ScanService(IDbContextFactory<PinventoryDbContext> dbFactory, MouserClient mouser, MouserImport import)
{
    public async Task<ScanMatch> ResolveAsync(ScannedLabel label, CancellationToken ct = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);

        // 1. Im Lager über Mouser-Nr. oder Hersteller-Teilenummer suchen.
        var mouserNo = Key(label.MouserPartNumber);
        var mpn = Key(label.PartNumber ?? (label.Source == LabelSource.Text ? label.Raw : null));
        if (mouserNo is not null || mpn is not null)
        {
            var variants = await db.PartVariants.AsNoTracking().Include(v => v.Part).Include(v => v.Package)
                .Where(v => v.MouserPartNumber != null || v.PartNumber != null).ToListAsync(ct);
            var found = variants.FirstOrDefault(v => mouserNo is not null && Key(v.MouserPartNumber) == mouserNo)
                        ?? variants.FirstOrDefault(v => mpn is not null && (Key(v.PartNumber) == mpn || Key(v.MouserPartNumber) == mpn));
            if (found is not null) return new ScanMatch { Label = label, Variant = found };
        }

        // 2. Unbekannt: bei Mouser nachschlagen und ein neues Bauteil vorschlagen. Übernommen wird nur ein Treffer,
        //    dessen Mouser-Nr. oder Hersteller-Teilenummer genau zum Etikett passt – ein ähnlicher Suchtreffer
        //    (z.B. für ein LCSC-Teil, das Mouser nicht führt) würde sonst als fremdes Bauteil angelegt.
        MouserPart? hit = null;
        string? error = null;
        var searched = false;
        if (mouser.IsConfigured && label.SearchTerm is { Length: > 1 })
        {
            var text = label.Source == LabelSource.Text ? label.Raw : null;
            var mouserNos = Keys(label.MouserPartNumber, text);
            var mpns = Keys(label.PartNumber, text);
            bool SameMouserNo(MouserPart p) => Key(p.MouserPartNumber) is { } k && mouserNos.Contains(k);
            bool SameMpn(MouserPart p) => Key(p.ManufacturerPartNumber) is { } k && mpns.Contains(k);

            searched = true;
            if (label.MouserPartNumber is not null)
            {
                var byNumber = await mouser.GetByPartNumberAsync(label.MouserPartNumber, ct: ct);
                if (byNumber is not null && (SameMouserNo(byNumber) || SameMpn(byNumber))) hit = byNumber;
            }
            // Nach der Hersteller-Teilenummer suchen; die Mouser-Nr. wurde oben schon genau abgefragt.
            if (hit is null && (label.PartNumber ?? label.SearchTerm) is { Length: > 1 } term)
            {
                var result = await mouser.SearchAsync(term, 10, ct);
                error = result.Error;
                hit = result.Parts.FirstOrDefault(SameMouserNo) ?? result.Parts.FirstOrDefault(SameMpn);
            }
        }

        if (hit is null)
            return new ScanMatch
            {
                Label = label,
                Name = label.PartNumber,
                Error = error ?? (label.PartNumber, searched) switch
                {
                    (null, false) => L("Keine Teilenummer im Code gefunden."),
                    (null, true) => L("Mouser kennt keine genau passende Teilenummer."),
                    (_, true) => L("Mouser kennt keine genau passende Teilenummer – das Bauteil wird nur mit der Teilenummer vom Etikett angelegt."),
                    _ => null,
                },
            };

        var parts = await Inventory.LoadPartsWithVariantsAsync(db);
        var categories = await db.Categories.AsNoTracking().ToListAsync(ct);
        var mappings = await db.CategoryMappings.AsNoTracking().ToListAsync(ct);
        var definitions = await db.AttributeDefinitions.AsNoTracking().ToListAsync(ct);
        var packages = await db.Packages.AsNoTracking().ToListAsync(ct);
        var suggestion = MouserMapping.Suggest(hit, categories, mappings, definitions, null);
        return new ScanMatch
        {
            Label = label,
            Mouser = hit,
            Name = suggestion.Name ?? Inventory.SuggestName(parts, null, hit.ManufacturerPartNumber),
            Value = suggestion.Value,
            CategoryId = suggestion.CategoryId,
            PackageId = PackageMatcher.Find(packages, hit)?.Id,
            Attributes = suggestion.Attributes,
        };
    }

    /// <summary>Lagert die Menge ein – legt das Bauteil bzw. die Ausführung bei Bedarf an.</summary>
    public async Task<ScanStockResult> StockInAsync(ScanMatch match, int quantity, int? locationId, CancellationToken ct = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var created = false;
        PartVariant variant;
        Part part;

        if (match.Variant is not null)
        {
            variant = await db.PartVariants.Include(v => v.Part).FirstAsync(v => v.Id == match.Variant.Id, ct);
            part = variant.Part!;
        }
        else
        {
            var hit = match.Mouser;
            var name = (match.Name ?? hit?.ManufacturerPartNumber ?? match.Label.PartNumber ?? "?").Trim();
            var partNumber = hit?.ManufacturerPartNumber ?? match.Label.PartNumber;
            var parts = await Inventory.LoadPartsWithVariantsAsync(db);
            // Gattungsnamen in beiden Sprachen prüfen ("Widerstand 10kΩ" = "Resistor 10kΩ").
            var existing = StarterData.NameVariants(name)
                .Select(n => Inventory.Find(parts, n, match.Value, match.PackageId, partNumber))
                .OrderBy(m => m.Kind switch { MatchKind.Duplicate => 0, MatchKind.NewVariant => 1, _ => 2 })
                .First();

            if (existing.Kind == MatchKind.Duplicate)
            {
                variant = await db.PartVariants.Include(v => v.Part).FirstAsync(v => v.Id == existing.Variant!.Id, ct);
                variant.PartNumber ??= partNumber;
                variant.MouserPartNumber ??= hit?.MouserPartNumber;
                part = variant.Part!;
            }
            else
            {
                variant = new PartVariant
                {
                    PackageId = match.PackageId,
                    Manufacturer = hit?.Manufacturer ?? match.Label.Manufacturer,
                    PartNumber = partNumber,
                    // Nur eine von Mouser bestätigte Nummer: Die Nr. vom Etikett ist geraten (Feld "P" im Format "123-…")
                    // und kann auch eine Kunden- oder Händlernummer sein – mit ihr würde die Aktualisierung fremde Daten holen.
                    MouserPartNumber = hit?.MouserPartNumber,
                    DatasheetUrl = hit?.DataSheetUrl,
                };
                if (existing.Kind == MatchKind.NewVariant)
                {
                    part = await db.Parts.FirstAsync(p => p.Id == existing.Part!.Id, ct);
                    variant.PartId = part.Id;
                    db.PartVariants.Add(variant);
                }
                else
                {
                    part = new Part
                    {
                        Name = name,
                        Value = match.Value,
                        Description = hit?.Description,
                        CategoryId = match.CategoryId,
                        Notes = match.Label.LcscPartNumber is { } lcsc ? $"LCSC {lcsc}" : null,
                        Variants = [variant],
                    };
                    db.Parts.Add(part);
                }
                created = true;
            }
            await db.SaveChangesAsync(ct);
            if (match.Attributes.Count > 0)
            {
                // Vorschläge (Eingabeform, z.B. "0,125") in Speicherwerte umwandeln.
                var ids = match.Attributes.Keys.ToList();
                var definitions = await db.AttributeDefinitions.AsNoTracking().Where(d => ids.Contains(d.Id)).ToListAsync(ct);
                var (stored, _) = Data.Attributes.Validate(definitions, match.Attributes.ToDictionary(a => a.Key, a => (string?)a.Value));
                await Data.Attributes.MergeValuesAsync(db, part.Id, stored);
            }
        }

        var note = match.Label.PurchaseOrder is { } po ? L("Scan · Bestellung {0}", po) : L("Scan");
        var (stock, stockCreated) = await Inventory.AddStockAsync(db, variant.Id, locationId, quantity, MovementType.Zugang, note);
        if (match.Mouser is not null)
        {
            await import.ApplyAsync(variant.Id, match.Mouser);
            if (created) await import.RememberCategoryAsync(match.Mouser.Category, part.CategoryId);
        }
        var total = await db.StockItems.Where(s => s.PartVariantId == variant.Id).SumAsync(s => s.Quantity, ct);
        var packageName = variant.PackageId is int pk ? (await db.Packages.FindAsync([pk], ct))?.Name : null;
        return new ScanStockResult(part.Id, variant.Id, stock.Id, stockCreated, Inventory.Title(part.Name, part.Value), packageName,
            quantity, total, created);
    }

    /// <summary>Vergleichsschlüssel für Teilenummern: ohne Leerzeichen, Groß/klein egal.</summary>
    private static string? Key(string? s) =>
        string.IsNullOrWhiteSpace(s) ? null : s.Replace(" ", "").Trim().ToUpperInvariant();

    private static HashSet<string> Keys(params string?[] values) => values.Select(Key).OfType<string>().ToHashSet();
}
