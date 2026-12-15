using Microsoft.EntityFrameworkCore;

namespace Pinventory.Data;

/// <summary>Belegung eines Lagerorts samt Unterorten: Einträge, Stückzahl, Nachbestellbedarf und die Teile darin.</summary>
public record Occupancy(int Entries, int Pieces, bool Low, List<string> Titles)
{
    public static readonly Occupancy Empty = new(0, 0, false, []);
}

/// <summary>Stapel, Box-Typen und Belegung von Boxen.</summary>
public static class Boxes
{
    /// <summary>
    /// Die Boxen einer Ebene als Stellplätze von links nach rechts: Boxen mit demselben Stellplatz bilden einen Stapel
    /// (kleinste Nummer zuerst = unten). Haben alle einen Stellplatz, bestimmt er die Reihenfolge, sonst die kleinste Boxnummer.
    /// </summary>
    public static List<List<StorageLocation>> Stacks(IEnumerable<StorageLocation> boxes)
    {
        var groups = new List<List<StorageLocation>>();
        foreach (var box in Lager.Ordered(boxes))
        {
            var stack = box.Slot is int slot ? groups.FirstOrDefault(g => g[0].Slot == slot) : null;
            if (stack is null) groups.Add([box]);
            else stack.Add(box);
        }
        return groups.All(g => g[0].Slot is not null) ? groups.OrderBy(g => g[0].Slot).ToList() : groups;
    }

    /// <summary>
    /// Weist einer Box einen Box-Typ zu und gleicht ihre Fächer an: fehlende werden angelegt, überzählige (leere) entfernt.
    /// Liegt in einem überzähligen Fach noch etwas, wird nichts geändert und diese Fächer kommen zurück.
    /// Ohne Typ bleiben die Fächer, wie sie sind. Speichern muss der Aufrufer.
    /// </summary>
    public static async Task<List<StorageLocation>> ApplyTypeAsync(PinventoryDbContext db, StorageLocation box, BoxType? type)
    {
        if (type is null)
        {
            box.BoxTypeId = null;
            return [];
        }

        var count = BoxLayout.Parse(type.Layout).Count;
        var compartments = await db.StorageLocations.Where(l => l.ParentId == box.Id && l.Kind == LocationKind.Fach).ToListAsync();
        var surplus = compartments.Where(f => f.Number > count).ToList();
        if (surplus.Count > 0)
        {
            var ids = surplus.Select(f => f.Id).ToList();
            var busy = await db.StockItems.Where(s => s.StorageLocationId != null && ids.Contains(s.StorageLocationId.Value) && s.Quantity > 0)
                .Select(s => s.StorageLocationId!.Value).ToListAsync();
            var parents = await db.StorageLocations.Where(l => l.ParentId != null && ids.Contains(l.ParentId.Value))
                .Select(l => l.ParentId!.Value).ToListAsync();
            var blocked = surplus.Where(f => busy.Contains(f.Id) || parents.Contains(f.Id)).ToList();
            if (blocked.Count > 0) return blocked;

            // Leere Bestandseinträge (Menge 0) behalten ihre Ausführung, verlieren aber das Fach.
            await Inventory.UnassignLocationsAsync(db, ids);
            db.StorageLocations.RemoveRange(surplus);
        }

        foreach (var number in Enumerable.Range(1, count).Except(compartments.Select(f => f.Number ?? 0)))
            db.StorageLocations.Add(new StorageLocation { ParentId = box.Id, Kind = LocationKind.Fach, Number = number, Name = L("Fach {0}", number) });
        box.BoxTypeId = type.Id;
        return [];
    }

    /// <summary>Belegung jedes Orts unterhalb von <paramref name="rootId"/> (einschließlich) – jede Box zählt auch, was in ihren Fächern liegt.</summary>
    public static async Task<Dictionary<int, Occupancy>> OccupancyAsync(PinventoryDbContext db, IReadOnlyCollection<StorageLocation> nodes, int rootId)
    {
        var subtree = Tree.SelfAndDescendants(nodes, rootId);
        var stock = await db.StockItems.AsNoTracking()
            .Where(s => s.StorageLocationId != null && subtree.Contains(s.StorageLocationId.Value))
            .Select(s => new
            {
                LocationId = s.StorageLocationId!.Value,
                s.Quantity,
                s.PartVariant!.Part!.Name,
                s.PartVariant.Part.Value,
                s.PartVariant.MinQuantity,
                Total = s.PartVariant.Stock.Sum(x => x.Quantity),
            })
            .ToListAsync();

        return subtree.ToDictionary(id => id, id =>
        {
            var ids = Tree.SelfAndDescendants(nodes, id);
            var items = stock.Where(s => ids.Contains(s.LocationId) && s.Quantity > 0).ToList();
            return new Occupancy(items.Count, items.Sum(s => s.Quantity),
                items.Any(s => s.MinQuantity > 0 && s.Total < s.MinQuantity),
                items.Select(s => Inventory.Title(s.Name, s.Value)).Distinct().Order(StringComparer.CurrentCultureIgnoreCase).ToList());
        });
    }
}
