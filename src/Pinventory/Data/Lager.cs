using System.Text.RegularExpressions;

namespace Pinventory.Data;

/// <summary>Lagernummern ("1-02-03"), Beschriftungen und Suche für Lagerorte.</summary>
public static partial class Lager
{
    /// <summary>
    /// Lagernummer eines Lagerorts: die Nummern vom Regal bis zur Box, ab der zweiten Stufe zweistellig ("1-02-03").
    /// Null, wenn der Ort selbst oder ein übergeordneter keine Nummer hat.
    /// </summary>
    public static Dictionary<int, string> Codes(IReadOnlyCollection<StorageLocation> nodes)
    {
        var byId = nodes.ToDictionary(n => n.Id);
        var result = new Dictionary<int, string>();
        foreach (var node in nodes)
        {
            var chain = Tree.SelfAndAncestors(nodes, node.Id).Select(id => byId[id]).ToList();
            if (chain.Any(n => n.Number is null)) continue;
            result[node.Id] = string.Join("-", chain.Select((n, i) => i == 0 ? n.Number!.Value.ToString() : n.Number!.Value.ToString("00")));
        }
        return result;
    }

    /// <summary>
    /// Baum der Lagerorte; der Pfad beginnt mit der Lagernummer ("1-02-03 · Regal 1 › Ebene 2 › Box 3"),
    /// damit Auswahllisten und Suche auch über die Nummer funktionieren.
    /// </summary>
    public static List<TreeEntry<StorageLocation>> Entries(IReadOnlyCollection<StorageLocation> nodes)
    {
        var codes = Codes(nodes);
        return Tree.Flatten(nodes)
            .OrderBy(e => SortKey(nodes, e.Node.Id))
            .Select(e => codes.TryGetValue(e.Node.Id, out var code) ? e with { Path = $"{code} · {e.Path}" } : e)
            .ToList();
    }

    /// <summary>Sortierung: numerisch nach Nummern (Regal 2 vor Regal 10), sonst nach Name.</summary>
    private static string SortKey(IReadOnlyCollection<StorageLocation> nodes, int id)
    {
        var byId = nodes.ToDictionary(n => n.Id);
        return string.Join("/", Tree.SelfAndAncestors(nodes, id).Select(i =>
            byId[i].Number is int n ? $"0{n:000000}" : $"1{byId[i].Name.ToLowerInvariant()}"));
    }

    /// <summary>Sortiert Geschwister: erst nach Nummer, dann nach Name.</summary>
    public static IOrderedEnumerable<StorageLocation> Ordered(IEnumerable<StorageLocation> nodes) =>
        nodes.OrderBy(n => n.Number ?? int.MaxValue).ThenBy(n => n.Name, StringComparer.CurrentCultureIgnoreCase);

    /// <summary>Kurze Beschriftung, z.B. "Ebene 2" – bzw. der Name, wenn es keine Nummer gibt.</summary>
    public static string Label(StorageLocation node) =>
        node.Number is int n && node.Kind != LocationKind.Ort ? $"{EnumText(node.Kind)} {n}" : node.Name;

    /// <summary>Lesbare Lage, z.B. "Regal 1 · Ebene 2 · Box 3".</summary>
    public static string Description(IReadOnlyCollection<StorageLocation> nodes, int id)
    {
        var byId = nodes.ToDictionary(n => n.Id);
        return string.Join(" · ", Tree.SelfAndAncestors(nodes, id).Select(i => Label(byId[i])));
    }

    /// <summary>Findet einen Lagerort über seine Nummer – "1-2-3", "1-02-03" und "1.2.3" sind gleichwertig.</summary>
    public static StorageLocation? FindByCode(IReadOnlyCollection<StorageLocation> nodes, string? code)
    {
        if (string.IsNullOrWhiteSpace(code)) return null;
        var numbers = CodeSeparator().Split(code.Trim()).Where(s => s.Length > 0).ToList();
        if (numbers.Count == 0 || numbers.Any(s => !int.TryParse(s, out _))) return null;

        int? parentId = null;
        StorageLocation? current = null;
        foreach (var number in numbers.Select(int.Parse))
        {
            current = nodes.FirstOrDefault(n => n.ParentId == parentId && n.Number == number);
            if (current is null) return null;
            parentId = current.Id;
        }
        return current;
    }

    /// <summary>Art, die beim Anlegen unterhalb eines Orts vorgeschlagen wird (Regal → Ebene → Box → Fach).</summary>
    public static LocationKind ChildKind(StorageLocation? parent) => parent?.Kind switch
    {
        null => LocationKind.Regal,
        LocationKind.Regal => LocationKind.Ebene,
        LocationKind.Ebene => LocationKind.Box,
        LocationKind.Box => LocationKind.Fach,
        _ => LocationKind.Ort,
    };

    [GeneratedRegex(@"[-./\s]+")]
    private static partial Regex CodeSeparator();
}
