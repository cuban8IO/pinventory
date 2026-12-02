using System.Globalization;
using System.Text;
using Microsoft.EntityFrameworkCore;

namespace Pinventory.Data;

public enum ItemState
{
    /// <summary>Alles im Projektlager.</summary>
    Kommissioniert,
    /// <summary>Genug im Lager, aber (noch) nicht im Projektlager.</summary>
    Vorhanden,
    /// <summary>Etwas da, aber zu wenig.</summary>
    Teilweise,
    /// <summary>Nichts da bzw. Bauteil gibt es im Lager nicht.</summary>
    Fehlt,
}

/// <summary>Menge aus einem Bestandseintrag, die einer Stücklisten-Position zugeteilt ist.</summary>
public record Allocation(ProjectItem Item, StockItem Stock, int Quantity, bool InProject);

/// <summary>
/// Bewertung einer Stücklisten-Position: Bedarf, Bestand, im Projektlager, Fehlmenge.
/// Bestand, den andere Positionen desselben Projekts brauchen, zählt nicht mit.
/// </summary>
public record ItemStatus(ProjectItem Item, string Title, string? Detail, int Needed, int Total, int InProject, int Missing,
    ItemState State, decimal? UnitPrice, string? Currency)
{
    public decimal? Cost => UnitPrice * Needed;
}

/// <summary>Berechnet Verfügbarkeit, Fehlteile und Kommissionierung für Projekte.</summary>
public static class ProjectPlanner
{

    /// <summary>Lädt alles, was für die Bewertung eines Projekts nötig ist.</summary>
    public static async Task<(Project? Project, List<Part> Parts, List<StorageLocation> Locations, Dictionary<int, string> Packages,
        Dictionary<int, List<PriceSnapshot>> Prices)> LoadAsync(PinventoryDbContext db, int projectId)
    {
        var project = await db.Projects.AsNoTracking().Include(p => p.Items).FirstOrDefaultAsync(p => p.Id == projectId);
        var parts = await db.Parts.AsNoTracking()
            .Include(p => p.Variants).ThenInclude(v => v.Stock)
            .AsSplitQuery().ToListAsync();
        var locations = await db.StorageLocations.AsNoTracking().ToListAsync();
        var packages = await db.Packages.AsNoTracking().ToDictionaryAsync(p => p.Id, p => p.Name);

        // Jeweils die letzte Preisstaffel je Ausführung (für die Kostenschätzung).
        var variantIds = project?.Items.Select(i => i.PartVariantId).OfType<int>()
            .Concat(project.Items.Where(i => i.PartVariantId is null && i.PartId is not null)
                .SelectMany(i => parts.FirstOrDefault(p => p.Id == i.PartId)?.Variants.Select(v => v.Id) ?? []))
            .Distinct().ToList() ?? [];
        var snapshots = await db.PriceSnapshots.AsNoTracking().Where(s => variantIds.Contains(s.PartVariantId)).ToListAsync();
        var prices = snapshots.GroupBy(s => s.PartVariantId).ToDictionary(g => g.Key, g =>
        {
            var last = g.Max(s => s.CapturedAt);
            return g.Where(s => s.CapturedAt == last).OrderBy(s => s.BreakQuantity).ToList();
        });
        return (project, parts, locations, packages, prices);
    }

    /// <summary>Bestand, aus dem eine Position bedient wird: die gewählte Ausführung oder alle Ausführungen des Bauteils.</summary>
    public static List<StockItem> SourceStock(ProjectItem item, IReadOnlyCollection<Part> parts)
    {
        var part = parts.FirstOrDefault(p => p.Id == item.PartId);
        if (part is null) return [];
        return part.Variants.Where(v => item.PartVariantId is null || v.Id == item.PartVariantId)
            .SelectMany(v => v.Stock).Where(s => s.Quantity > 0).ToList();
    }

    /// <summary>
    /// Teilt den Bestand auf die Positionen auf – jedes Stück nur einmal, zuerst aus dem Projektlager, dann große Bestände.
    /// Positionen mit fester Ausführung kommen vor denen mit beliebiger Bauform, weil diese ausweichen können.
    /// </summary>
    public static List<Allocation> Allocate(Project project, IReadOnlyCollection<Part> parts, IReadOnlyCollection<StorageLocation> locations)
    {
        var projectLocations = ProjectLocations(project, locations);
        bool InProject(StockItem s) => s.StorageLocationId is int l && projectLocations.Contains(l);

        var allocations = new List<Allocation>();
        var used = new Dictionary<int, int>();
        foreach (var item in project.Items.OrderBy(i => i.PartVariantId is null).ThenBy(i => i.SortOrder).ThenBy(i => i.Id))
        {
            var open = item.Quantity * project.BuildQuantity;
            foreach (var stock in SourceStock(item, parts).OrderByDescending(InProject).ThenByDescending(s => s.Quantity))
            {
                if (open <= 0) break;
                var take = Math.Min(open, stock.Quantity - used.GetValueOrDefault(stock.Id));
                if (take <= 0) continue;
                allocations.Add(new Allocation(item, stock, take, InProject(stock)));
                used[stock.Id] = used.GetValueOrDefault(stock.Id) + take;
                open -= take;
            }
        }
        return allocations;
    }

    public static List<ItemStatus> Evaluate(Project project, IReadOnlyCollection<Part> parts, IReadOnlyCollection<StorageLocation> locations,
        IReadOnlyDictionary<int, string> packages, IReadOnlyDictionary<int, List<PriceSnapshot>> prices)
    {
        var projectLocations = ProjectLocations(project, locations);
        var allocations = Allocate(project, parts, locations);
        // Was andere Positionen desselben Projekts von einem Bestand beanspruchen.
        int UsedByOthers(StockItem stock, ProjectItem item) => allocations.Where(a => a.Stock.Id == stock.Id && a.Item != item).Sum(a => a.Quantity);
        return project.Items.OrderBy(i => i.SortOrder).ThenBy(i => i.Id).Select(item =>
        {
            var part = parts.FirstOrDefault(p => p.Id == item.PartId);
            var variant = part?.Variants.FirstOrDefault(v => v.Id == item.PartVariantId);
            var stock = SourceStock(item, parts).Select(s => (s.StorageLocationId, Quantity: s.Quantity - UsedByOthers(s, item))).ToList();
            var needed = item.Quantity * project.BuildQuantity;
            var total = stock.Sum(s => s.Quantity);
            var inProject = stock.Where(s => s.StorageLocationId is int l && projectLocations.Contains(l)).Sum(s => s.Quantity);
            var missing = Math.Max(0, needed - total);
            var state = needed == 0 ? ItemState.Kommissioniert
                : inProject >= needed ? ItemState.Kommissioniert
                : total >= needed ? ItemState.Vorhanden
                : total > 0 ? ItemState.Teilweise
                : ItemState.Fehlt;

            string title, detail;
            if (part is not null)
            {
                title = Inventory.Title(part.Name, part.Value);
                detail = variant is not null
                    ? Inventory.Describe(variant, variant.PackageId is int pk ? packages.GetValueOrDefault(pk) : null)
                    : string.Join(", ", part.Variants.Select(v => v.PackageId is int pk ? packages.GetValueOrDefault(pk) : null).OfType<string>().Distinct());
            }
            else
            {
                title = Inventory.Title(item.Name ?? item.PartNumber ?? L("(ohne Namen)"), item.Value);
                detail = string.Join(" · ", new[] { item.Footprint, item.Manufacturer, item.PartNumber }.Where(s => !string.IsNullOrWhiteSpace(s)));
            }

            var (price, currency) = UnitPrice(item, part, prices, needed);
            return new ItemStatus(item, title, detail.Length == 0 ? null : detail, needed, total, inProject, missing, state, price, currency);
        }).ToList();
    }

    /// <summary>Stückpreis bei der benötigten Menge aus der letzten Mouser-Preisstaffel (günstigste passende Ausführung).</summary>
    private static (decimal?, string?) UnitPrice(ProjectItem item, Part? part, IReadOnlyDictionary<int, List<PriceSnapshot>> prices, int needed)
    {
        var variantIds = item.PartVariantId is int vid ? [vid] : part?.Variants.Select(v => v.Id).ToList() ?? [];
        var candidates = variantIds.Where(prices.ContainsKey).Select(id =>
        {
            var breaks = prices[id];
            var hit = breaks.LastOrDefault(b => b.BreakQuantity <= Math.Max(1, needed)) ?? breaks.First();
            return hit;
        }).ToList();
        var best = candidates.OrderBy(c => c.Price).FirstOrDefault();
        return best is null ? (null, null) : (best.Price, best.Currency);
    }

    public static HashSet<int> ProjectLocations(Project project, IReadOnlyCollection<StorageLocation> locations) =>
        project.StorageLocationId is int id ? Tree.SelfAndDescendants(locations, id) : [];

    /// <summary>Welche Mengen von wo ins Projektlager umgebucht werden müssen – alles Zugeteilte, das noch nicht dort liegt.</summary>
    public static List<(StockItem From, int Quantity, ItemStatus Status)> PickPlan(Project project, IReadOnlyList<ItemStatus> statuses,
        IReadOnlyCollection<Part> parts, IReadOnlyCollection<StorageLocation> locations) =>
        Allocate(project, parts, locations).Where(a => !a.InProject)
            .Select(a => (a.Stock, a.Quantity, statuses.First(s => s.Item == a.Item))).ToList();

    /// <summary>Fehlteilliste als CSV (Semikolon, für Excel und den Mouser-BOM-Import).</summary>
    public static string MissingCsv(Project project, IEnumerable<ItemStatus> statuses, IReadOnlyCollection<Part> parts)
    {
        var sb = new StringBuilder();
        sb.AppendLine("Mouser Part Number;Manufacturer Part Number;Manufacturer;Quantity;Description;References");
        foreach (var s in statuses.Where(s => s.Missing > 0))
        {
            var part = parts.FirstOrDefault(p => p.Id == s.Item.PartId);
            var variant = part?.Variants.FirstOrDefault(v => v.Id == s.Item.PartVariantId)
                          ?? part?.Variants.FirstOrDefault(v => !string.IsNullOrEmpty(v.MouserPartNumber))
                          ?? part?.Variants.FirstOrDefault();
            var mouser = variant?.MouserPartNumber ?? s.Item.MouserPartNumber;
            var mpn = variant?.PartNumber ?? s.Item.PartNumber;
            var maker = variant?.Manufacturer ?? s.Item.Manufacturer;
            var minimum = variant?.Mouser?.MinOrderQuantity ?? 1;
            var quantity = Math.Max(s.Missing, minimum);
            sb.AppendLine(string.Join(";", Csv(mouser), Csv(mpn), Csv(maker), quantity.ToString(CultureInfo.InvariantCulture),
                Csv($"{s.Title} {s.Detail}".Trim()), Csv(s.Item.References)));
        }
        return sb.ToString();
    }

    private static string Csv(string? value)
    {
        if (string.IsNullOrEmpty(value)) return "";
        return value.IndexOfAny([';', '"', '\n', '\r']) >= 0 ? $"\"{value.Replace("\"", "\"\"")}\"" : value;
    }

    public static string Money(decimal value, string? currency) =>
        value.ToString(value < 1 ? "0.000" : "0.00", CultureInfo.CurrentCulture) + (currency is null or "EUR" ? " €" : $" {currency}");
}
