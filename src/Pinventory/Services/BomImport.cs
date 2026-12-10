using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using Pinventory.Data;

namespace Pinventory.Services;

/// <summary>Bedeutung einer Spalte in der BOM.</summary>
public enum BomColumn
{
    Ignorieren,
    Referenzen,
    Menge,
    Wert,
    Footprint,
    Bezeichnung,
    Teilenummer,
    Hersteller,
    MouserNr,
    LcscNr,
    NichtBestuecken,
}

/// <summary>Eine gelesene CSV-Tabelle mit erkannter Spaltenzuordnung.</summary>
public class BomTable
{
    public string Format { get; set; } = "CSV";
    public List<string> Headers { get; set; } = [];
    public List<string[]> Rows { get; set; } = [];
    public List<BomColumn> Mapping { get; set; } = [];
}

/// <summary>Eine Zeile der Stückliste – nach der Spaltenzuordnung.</summary>
public class BomLine
{
    public int Index { get; set; }
    public string? References { get; set; }
    public int Quantity { get; set; }
    public string? Value { get; set; }
    public string? Footprint { get; set; }
    public string? Name { get; set; }
    public string? PartNumber { get; set; }
    public string? Manufacturer { get; set; }
    public string? MouserNumber { get; set; }
    public string? LcscNumber { get; set; }
    public bool DoNotPopulate { get; set; }

    /// <summary>Aus dem Footprint erkannte Bauform.</summary>
    public Package? Package { get; set; }

    // ---- Abgleich mit dem Lager ----
    public int? PartId { get; set; }
    public int? VariantId { get; set; }
    public string? MatchInfo { get; set; }
    public int Stock { get; set; }

    // ---- Mouser ----
    public List<BomCandidate> Candidates { get; set; } = [];
    public int SelectedCandidate { get; set; }
    public string? SearchInfo { get; set; }
    public bool Include { get; set; } = true;

    public BomCandidate? Candidate => SelectedCandidate >= 0 && SelectedCandidate < Candidates.Count ? Candidates[SelectedCandidate] : null;

    /// <summary>Anzeigename: Bezeichnung bzw. Wert ("NE555", "10k").</summary>
    public string Title => string.Join(" ", new[] { Name, Value }.Where(s => !string.IsNullOrWhiteSpace(s)).Distinct()).Trim() is { Length: > 0 } t ? t : PartNumber ?? L("(ohne Wert)");
}

/// <summary>Ein Mouser-Vorschlag für eine BOM-Zeile mit Bewertung und Bestellmenge.</summary>
public record BomCandidate(MouserPart Part, Package? Package, int Score, int OrderQuantity, decimal? UnitPrice, string? Currency)
{
    public decimal? Total => UnitPrice * OrderQuantity;
}

/// <summary>Liest KiCad- und JLCPCB-Stücklisten, gleicht sie mit dem Lager ab und bewertet Mouser-Kandidaten.</summary>
public static partial class BomImport
{

    /// <summary>Spaltennamen (klein, nur Buchstaben/Ziffern) → Bedeutung. KiCad, JLCPCB und übliche Varianten.</summary>
    private static readonly Dictionary<string, BomColumn> HeaderNames = new()
    {
        ["reference"] = BomColumn.Referenzen, ["references"] = BomColumn.Referenzen, ["ref"] = BomColumn.Referenzen,
        ["refs"] = BomColumn.Referenzen, ["designator"] = BomColumn.Referenzen, ["designators"] = BomColumn.Referenzen,
        ["referenz"] = BomColumn.Referenzen, ["referenzen"] = BomColumn.Referenzen,
        ["qty"] = BomColumn.Menge, ["quantity"] = BomColumn.Menge, ["qnty"] = BomColumn.Menge, ["menge"] = BomColumn.Menge,
        ["anzahl"] = BomColumn.Menge, ["count"] = BomColumn.Menge,
        ["value"] = BomColumn.Wert, ["wert"] = BomColumn.Wert, ["comment"] = BomColumn.Wert, ["val"] = BomColumn.Wert,
        ["footprint"] = BomColumn.Footprint, ["package"] = BomColumn.Footprint, ["bauform"] = BomColumn.Footprint, ["case"] = BomColumn.Footprint,
        ["description"] = BomColumn.Bezeichnung, ["beschreibung"] = BomColumn.Bezeichnung, ["cmpname"] = BomColumn.Bezeichnung,
        ["libpart"] = BomColumn.Bezeichnung, ["symbol"] = BomColumn.Bezeichnung, ["name"] = BomColumn.Bezeichnung,
        ["mpn"] = BomColumn.Teilenummer, ["manufacturerpartnumber"] = BomColumn.Teilenummer, ["mfrpartnumber"] = BomColumn.Teilenummer,
        ["mfrpn"] = BomColumn.Teilenummer, ["manufacturerpn"] = BomColumn.Teilenummer, ["partnumber"] = BomColumn.Teilenummer,
        ["mfrpartno"] = BomColumn.Teilenummer, ["herstellerteilenummer"] = BomColumn.Teilenummer, ["teilenummer"] = BomColumn.Teilenummer,
        ["manufacturer"] = BomColumn.Hersteller, ["mfr"] = BomColumn.Hersteller, ["hersteller"] = BomColumn.Hersteller,
        ["manufacturername"] = BomColumn.Hersteller,
        ["mouser"] = BomColumn.MouserNr, ["mouserpartnumber"] = BomColumn.MouserNr, ["mouserpn"] = BomColumn.MouserNr,
        ["mouserno"] = BomColumn.MouserNr, ["mousernr"] = BomColumn.MouserNr, ["mouserpart"] = BomColumn.MouserNr,
        ["lcsc"] = BomColumn.LcscNr, ["lcscpart"] = BomColumn.LcscNr, ["lcscpartnumber"] = BomColumn.LcscNr, ["lcscpn"] = BomColumn.LcscNr,
        ["jlcpcbpart"] = BomColumn.LcscNr, ["jlcpcbpartnumber"] = BomColumn.LcscNr, ["supplierpart"] = BomColumn.LcscNr,
        ["dnp"] = BomColumn.NichtBestuecken, ["donotpopulate"] = BomColumn.NichtBestuecken, ["excludefrombom"] = BomColumn.NichtBestuecken,
        ["exclude"] = BomColumn.NichtBestuecken,
    };

    // ---------- CSV lesen ----------

    /// <summary>
    /// Text der hochgeladenen Datei: UTF-8 (KiCad, JLCPCB), UTF-16 mit BOM (Excel „Unicode-Text“), sonst Windows-1252
    /// (ältere Excel-Exporte) – nicht Latin1, sonst werden „ “ € – zu Steuerzeichen.
    /// </summary>
    public static string Decode(byte[] bytes)
    {
        if (bytes is [0xFF, 0xFE, ..]) return Encoding.Unicode.GetString(bytes, 2, bytes.Length - 2);
        if (bytes is [0xFE, 0xFF, ..]) return Encoding.BigEndianUnicode.GetString(bytes, 2, bytes.Length - 2);
        try
        {
            return new UTF8Encoding(false, throwOnInvalidBytes: true).GetString(bytes);
        }
        catch (DecoderFallbackException)
        {
            return CodePagesEncodingProvider.Instance.GetEncoding(1252)!.GetString(bytes);
        }
    }

    public static BomTable Parse(string content)
    {
        content = content.TrimStart('﻿');
        var firstLine = content.Split('\n', '\r').FirstOrDefault(l => l.Trim().Length > 0) ?? "";
        char delimiter;
        if (firstLine.Trim() is ['s' or 'S', 'e' or 'E', 'p' or 'P', '=', var sep])
        {
            // Excel-Kennung "sep=;" in der ersten Zeile: Trennzeichen übernehmen, Zeile überspringen.
            delimiter = sep;
            content = content[(content.IndexOf(firstLine, StringComparison.Ordinal) + firstLine.Length)..];
        }
        else delimiter = new[] { ',', ';', '\t' }.OrderByDescending(d => CountOutsideQuotes(firstLine, d)).First();
        var records = ReadCsv(content, delimiter).Where(r => r.Any(c => !string.IsNullOrWhiteSpace(c))).ToList();
        if (records.Count == 0) return new BomTable();

        var headers = records[0].Select(h => h.Trim()).ToList();
        var mapping = headers.Select(h => HeaderNames.GetValueOrDefault(Key(h), BomColumn.Ignorieren)).ToList();
        // Jede Bedeutung nur einmal – die erste passende Spalte gewinnt.
        for (var i = 0; i < mapping.Count; i++)
            if (mapping[i] != BomColumn.Ignorieren && mapping.IndexOf(mapping[i]) != i) mapping[i] = BomColumn.Ignorieren;

        var keys = headers.Select(Key).ToHashSet();
        var format = keys.Contains("designator") && (keys.Contains("comment") || keys.Any(k => k.StartsWith("lcsc") || k.StartsWith("jlcpcb")))
            ? "JLCPCB"
            : keys.Any(k => k is "reference" or "references" or "refs" or "ref") && keys.Contains("footprint") ? "KiCad" : "CSV";

        return new BomTable { Format = format, Headers = headers, Rows = records.Skip(1).ToList(), Mapping = mapping };
    }

    private static string Key(string header) => new(header.ToLowerInvariant().Where(char.IsLetterOrDigit).ToArray());

    private static int CountOutsideQuotes(string line, char delimiter) =>
        ReadCsv(line, delimiter).FirstOrDefault() is { } fields ? fields.Length - 1 : 0;

    /// <summary>
    /// CSV nach RFC 4180: Anführungszeichen leiten nur am Feldanfang ein Feld in Anführungszeichen ein – ein <c>"</c> mitten
    /// im Wert (<c>Header 0.1" 1x04</c>) bleibt ein Zeichen. Zeilenenden: <c>\r\n</c>, <c>\n</c> und <c>\r</c> allein.
    /// </summary>
    internal static IEnumerable<string[]> ReadCsv(string content, char delimiter)
    {
        var fields = new List<string>();
        var field = new StringBuilder();
        var quoted = false;
        var fieldStart = true;
        for (var i = 0; i < content.Length; i++)
        {
            var c = content[i];
            if (quoted)
            {
                if (c == '"' && i + 1 < content.Length && content[i + 1] == '"') { field.Append('"'); i++; }
                else if (c == '"') quoted = false;
                else field.Append(c);
                continue;
            }
            if (c == '"' && fieldStart)
            {
                field.Clear(); // Leerzeichen vor dem Anführungszeichen (", "a"") gehören nicht zum Wert
                quoted = true;
                fieldStart = false;
            }
            else if (c == delimiter)
            {
                fields.Add(field.ToString());
                field.Clear();
                fieldStart = true;
            }
            else if (c is '\n' or '\r')
            {
                if (c == '\r' && i + 1 < content.Length && content[i + 1] == '\n') i++;
                fields.Add(field.ToString());
                field.Clear();
                fieldStart = true;
                yield return fields.ToArray();
                fields.Clear();
            }
            else
            {
                field.Append(c);
                if (c is not (' ' or '\t')) fieldStart = false;
            }
        }
        if (field.Length > 0 || fields.Count > 0)
        {
            fields.Add(field.ToString());
            yield return fields.ToArray();
        }
    }

    // ---------- Zeilen bilden ----------

    public static List<BomLine> BuildLines(BomTable table, IReadOnlyCollection<Package> packages)
    {
        string? Get(string[] row, BomColumn column)
        {
            var index = table.Mapping.IndexOf(column);
            if (index < 0 || index >= row.Length) return null;
            var value = row[index].Trim();
            return value.Length == 0 || value is "~" or "-" or "N/A" ? null : value;
        }

        var lines = new List<BomLine>();
        foreach (var row in table.Rows)
        {
            var references = Get(row, BomColumn.Referenzen);
            var quantityText = Get(row, BomColumn.Menge);
            var refCount = references?.Split([',', ' ', ';'], StringSplitOptions.RemoveEmptyEntries).Length ?? 0;
            var quantity = int.TryParse(quantityText, NumberStyles.Integer, CultureInfo.InvariantCulture, out var q) && q > 0 ? q : Math.Max(1, refCount);
            var dnp = Get(row, BomColumn.NichtBestuecken) is { } flag && flag.ToLowerInvariant() is "1" or "x" or "yes" or "ja" or "true" or "dnp";

            var line = new BomLine
            {
                Index = lines.Count,
                References = references,
                Quantity = quantity,
                Value = Get(row, BomColumn.Wert),
                Footprint = Get(row, BomColumn.Footprint),
                Name = Get(row, BomColumn.Bezeichnung),
                PartNumber = Get(row, BomColumn.Teilenummer),
                Manufacturer = Get(row, BomColumn.Hersteller),
                MouserNumber = Get(row, BomColumn.MouserNr),
                LcscNumber = Get(row, BomColumn.LcscNr),
                DoNotPopulate = dnp,
            };
            if (line.Value is null && line.Name is null && line.PartNumber is null && line.References is null) continue;
            line.Package = PackageMatcher.FindInText(packages, line.Footprint);
            line.Include = !dnp;
            lines.Add(line);
        }
        return lines;
    }

    // ---------- Werte vergleichen ----------

    [GeneratedRegex(@"^(\d+)([kKmMrRuUnNpP])(\d+)$")]
    private static partial Regex RNotation();

    [GeneratedRegex(@"^(\d+(?:\.\d+)?)(meg|MEG|[pnumkKMgG]?)(f|h|v|a|w|hz)?$")]
    private static partial Regex NumberWithPrefix();

    /// <summary>
    /// Vergleichsschlüssel für Werte: "4k7", "4,7kΩ", "4.7k ohm" → gleich; "100n", "100nF", "0,1µF" → gleich.
    /// Texte ohne Zahl (z.B. "NE555") werden nur vereinfacht verglichen.
    /// </summary>
    public static string? ValueKey(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return null;
        var v = value.Trim().Replace(" ", "").Replace(',', '.').Replace("µ", "u").Replace("μ", "u").Replace("Hz", "hz").Replace("HZ", "hz");
        // "10R" (KiCad-Schreibweise) ist 10 Ω; "4R7" behandelt RNotation unten.
        v = Regex.Replace(v, @"(Ω|ohms?|OHMS?|Ohms?|(?<=\d)[rR])$", "");
        var r = RNotation().Match(v);
        if (r.Success)
        {
            var prefix = r.Groups[2].Value is "r" or "R" ? "" : r.Groups[2].Value;
            v = $"{r.Groups[1].Value}.{r.Groups[3].Value}{prefix}";
        }
        // "M" bleibt Mega, "m" milli; alles andere ohne Groß/Klein.
        var m = NumberWithPrefix().Match(v.Length > 0 && v[^1] is 'F' or 'H' or 'V' or 'A' or 'W' ? v[..^1] + char.ToLowerInvariant(v[^1]) : v);
        if (m.Success && double.TryParse(m.Groups[1].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out var number))
        {
            number *= m.Groups[2].Value switch
            {
                "p" => 1e-12, "n" => 1e-9, "u" => 1e-6, "m" => 1e-3, "k" or "K" => 1e3, "M" or "meg" or "MEG" => 1e6, "g" or "G" => 1e9, _ => 1,
            };
            return "#" + number.ToString("G6", CultureInfo.InvariantCulture);
        }
        return v.ToLowerInvariant();
    }

    // ---------- Abgleich mit dem Lager ----------

    /// <summary>Sucht für jede Zeile ein passendes Bauteil bzw. eine Ausführung im Lager.</summary>
    public static void MatchInventory(IEnumerable<BomLine> lines, IReadOnlyCollection<Part> parts, IReadOnlyDictionary<int, string> packageNames)
    {
        foreach (var line in lines)
        {
            line.PartId = null;
            line.VariantId = null;
            line.MatchInfo = null;
            line.Stock = 0;

            // 1. Teilenummer bzw. Mouser-Nr.
            var numbers = new[] { line.PartNumber, line.MouserNumber, line.Value }.Where(s => !string.IsNullOrWhiteSpace(s)).ToList();
            var byNumber = parts.SelectMany(p => p.Variants.Select(v => (Part: p, Variant: v)))
                .FirstOrDefault(x => numbers.Any(n => Inventory.SameText(x.Variant.PartNumber, n) || Inventory.SameText(x.Variant.MouserPartNumber, n)));
            if (byNumber.Variant is not null)
            {
                Assign(line, byNumber.Part, byNumber.Variant, L("Teilenummer"), packageNames);
                continue;
            }

            // 2. Wert bzw. Name ("10k" → Widerstand 10kΩ, "NE555" → NE555) – bevorzugt mit gleicher Bauform.
            var keys = new[] { ValueKey(line.Value), ValueKey(line.Name) }.OfType<string>().ToHashSet();
            if (keys.Count == 0) continue;
            var candidates = parts.Where(p => keys.Contains(ValueKey(p.Value) ?? "\0") || keys.Contains(ValueKey(p.Name) ?? "\0")).ToList();
            if (line.Package is not null)
            {
                var exact = candidates.SelectMany(p => p.Variants.Where(v => v.PackageId == line.Package.Id).Select(v => (Part: p, Variant: v)))
                    .OrderByDescending(x => x.Variant.TotalQuantity).FirstOrDefault();
                if (exact.Variant is not null)
                {
                    Assign(line, exact.Part, exact.Variant, L("Wert + Bauform"), packageNames);
                    continue;
                }
            }
            var any = candidates.OrderByDescending(p => p.Variants.Sum(v => v.TotalQuantity)).FirstOrDefault();
            if (any is not null)
            {
                // Ohne passende Bauform zählt der Bestand nicht – nur als Hinweis anzeigen.
                line.MatchInfo = line.Package is null
                    ? L("Wert passt: {0}", Inventory.Title(any.Name, any.Value))
                    : L("nur andere Bauform im Lager: {0} ({1})", Inventory.Title(any.Name, any.Value),
                        string.Join(", ", any.Variants.Select(v => v.PackageId is int pk ? packageNames.GetValueOrDefault(pk) : null).OfType<string>().Distinct()));
                if (line.Package is null) Assign(line, any, null, L("Wert"), packageNames);
            }
        }
    }

    private static void Assign(BomLine line, Part part, PartVariant? variant, string how, IReadOnlyDictionary<int, string> packageNames)
    {
        line.PartId = part.Id;
        line.VariantId = variant?.Id;
        line.Stock = variant?.TotalQuantity ?? part.Variants.Sum(v => v.TotalQuantity);
        var detail = variant is null ? "" : $" · {Inventory.Describe(variant, variant.PackageId is int pk ? packageNames.GetValueOrDefault(pk) : null)}";
        line.MatchInfo = $"{Inventory.Title(part.Name, part.Value)}{detail} ({how})";
    }

    /// <summary>
    /// Verfügbarer Bestand und Fehlmenge je Zeile. Zeilen mit demselben Bauteil teilen sich den Bestand wie in einem Projekt
    /// (<see cref="ProjectPlanner.Allocate"/>) – jedes Stück zählt nur einmal.
    /// </summary>
    public static Dictionary<BomLine, (int Available, int Missing)> Availability(IReadOnlyCollection<BomLine> lines, int buildQuantity,
        IReadOnlyCollection<Part> parts)
    {
        var items = lines.ToDictionary(l => l, l => new ProjectItem
        {
            PartId = l.PartId,
            PartVariantId = l.VariantId,
            Quantity = l.Quantity,
            SortOrder = l.Index,
            Name = l.Title,
        });
        var project = new Project { BuildQuantity = buildQuantity, Items = [.. items.Values] };
        var statuses = ProjectPlanner.Evaluate(project, parts, [], new Dictionary<int, string>(), new Dictionary<int, List<PriceSnapshot>>())
            .ToDictionary(s => s.Item);
        return items.ToDictionary(x => x.Key, x => (statuses[x.Value].Total, statuses[x.Value].Missing));
    }

    // ---------- Mouser ----------

    /// <summary>Suchbegriff für Mouser: Teilenummer, sonst Bauteilart + Wert + Bauform ("resistor 10k 0805").</summary>
    public static string? MouserQuery(BomLine line)
    {
        if (!string.IsNullOrWhiteSpace(line.MouserNumber)) return line.MouserNumber;
        if (!string.IsNullOrWhiteSpace(line.PartNumber)) return line.PartNumber;
        var kind = Kind(line);
        var value = line.Value ?? line.Name;
        if (value is null) return null;
        return kind is null
            ? $"{value} {line.Package?.Name}".Trim()
            : $"{kind} {value} {line.Package?.Name}".Trim();
    }

    /// <summary>Bauteilart aus Referenz bzw. Footprint (R → resistor, C → capacitor …) – für die Suche nach passiven Teilen.</summary>
    private static string? Kind(BomLine line)
    {
        var reference = line.References?.TrimStart().FirstOrDefault(char.IsLetter) ?? ' ';
        var footprint = line.Footprint ?? "";
        if (reference == 'R' || footprint.Contains("Resistor", StringComparison.OrdinalIgnoreCase) || footprint.StartsWith("R_")) return "resistor";
        if (reference == 'C' || footprint.Contains("Capacitor", StringComparison.OrdinalIgnoreCase) || footprint.StartsWith("C_")) return "capacitor";
        if (reference == 'L' || footprint.Contains("Inductor", StringComparison.OrdinalIgnoreCase) || footprint.StartsWith("L_")) return "inductor";
        return null;
    }

    /// <summary>Bewertet Mouser-Treffer: Teilenummer, Bauform, Wert, Lieferbarkeit, Lebenszyklus – dann Preis.</summary>
    public static List<BomCandidate> RankCandidates(BomLine line, IEnumerable<MouserPart> hits, IReadOnlyCollection<Package> packages, int needed)
    {
        var valueKey = ValueKey(line.Value);
        return hits.Select(hit =>
            {
                var package = PackageMatcher.Find(packages, hit);
                var score = 0;
                if (Inventory.SameText(hit.ManufacturerPartNumber, line.PartNumber) || Inventory.SameText(hit.MouserPartNumber, line.MouserNumber)) score += 10;
                if (line.Package is not null && package?.Id == line.Package.Id) score += 4;
                else if (line.Package is not null && package is not null) score -= 4;
                if (valueKey is not null && valueKey.StartsWith('#') && DescriptionHasValue(hit.Description, valueKey)) score += 3;
                if (hit.InStock is int stock && stock >= needed) score += 2;
                if (hit.LifecycleStatus is { } s && (s.Contains("Obsolete", StringComparison.OrdinalIgnoreCase)
                                                     || s.Contains("End of Life", StringComparison.OrdinalIgnoreCase)
                                                     || s.Contains("Not Recommended", StringComparison.OrdinalIgnoreCase))) score -= 5;

                return WithOrder(new BomCandidate(hit, package, score, 0, null, null), needed);
            })
            .OrderByDescending(c => c.Score)
            .ThenBy(c => c.Total ?? decimal.MaxValue)
            .Take(3)
            .ToList();
    }

    /// <summary>Setzt Bestellmenge und Staffelpreis eines Vorschlags für die benötigte Menge.</summary>
    public static BomCandidate WithOrder(BomCandidate candidate, int needed)
    {
        var hit = candidate.Part;
        var orderQuantity = OrderQuantity(needed, hit.MinOrderQuantity, hit.OrderMultiple);
        var priceBreak = hit.PriceBreaks.LastOrDefault(b => b.Quantity <= orderQuantity) ?? hit.PriceBreaks.FirstOrDefault();
        return candidate with { OrderQuantity = orderQuantity, UnitPrice = priceBreak?.Price, Currency = priceBreak?.Currency };
    }

    /// <summary>Bestellmenge: mindestens die Mindestmenge, aufgerundet auf das Bestellvielfache.</summary>
    public static int OrderQuantity(int needed, int? minimum, int? multiple)
    {
        var quantity = Math.Max(Math.Max(1, needed), minimum ?? 1);
        var mult = Math.Max(1, multiple ?? 1);
        return (int)Math.Ceiling(quantity / (double)mult) * mult;
    }

    /// <summary>Steckt der Wert in der Mouser-Beschreibung? ("10kOhms", "0.1uF", "100nF" …)</summary>
    private static bool DescriptionHasValue(string description, string valueKey) =>
        Regex.Matches(description, @"(\d+(?:[.,]\d+)?)\s?(MEG|[kKMmuµμnpG])?\s?(Ohms?|OHMS?|Ω|F|H)?(?![A-Za-z])")
            .Select(m => ValueKey(m.Value.Replace(" ", ""))).Any(k => k == valueKey);

    // ---------- Ergebnis ----------

    /// <summary>Bestellvorschlag als CSV für den Mouser-BOM-Import.</summary>
    public static string OrderCsv(IEnumerable<(BomLine Line, int Missing)> rows)
    {
        var sb = new StringBuilder();
        sb.AppendLine("Mouser Part Number;Manufacturer Part Number;Manufacturer;Quantity;Unit Price;Description;References");
        foreach (var (line, missing) in rows)
        {
            var c = line.Candidate;
            var quantity = c?.OrderQuantity ?? missing;
            sb.AppendLine(string.Join(";",
                Csv(c?.Part.MouserPartNumber ?? line.MouserNumber), Csv(c?.Part.ManufacturerPartNumber ?? line.PartNumber),
                Csv(c?.Part.Manufacturer ?? line.Manufacturer), quantity.ToString(CultureInfo.InvariantCulture),
                c?.UnitPrice is decimal p ? p.ToString("0.0000", CultureInfo.InvariantCulture) : "",
                Csv(c?.Part.Description ?? line.Title), Csv(line.References)));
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
