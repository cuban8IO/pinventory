using System.Globalization;
using System.Text.RegularExpressions;
using Pinventory.Data;

namespace Pinventory.Services;

/// <summary>Werte, die aus einem Mouser-Treffer für das Formular vorgeschlagen werden.</summary>
/// <param name="Name">Gattungsname für passive Bauteile ("Widerstand"), damit 0805 und 0603 beim selben Bauteil landen.</param>
public record MouserSuggestion(int? CategoryId, string? Value, Dictionary<int, string> Attributes, string? Name = null);

/// <summary>
/// Leitet aus einem Mouser-Treffer Kategorie, Wert (z.B. "10kΩ") und Eigenschaften (z.B. U_R = 40 V) ab.
/// Kategorie: zuerst gelernte Zuordnungen, sonst Stichwortregeln. Werte: aus der Beschreibung ("Schottky Diodes 40V 3A").
/// </summary>
public static partial class MouserMapping
{

    /// <summary>Stichwort in Mouser-Kategorie/Beschreibung → eigene Kategorie (Name). Reihenfolge zählt.</summary>
    private static readonly (Regex Pattern, string Category)[] Rules =
    [
        (R(@"Optocoupler|Optoisolator|Opto-?coupler"), "Optokoppler"),
        (R(@"Photodiode|Phototransistor|Ambient Light"), "Fotodioden & -transistoren"),
        (R(@"Zener"), "Z-Dioden"),
        (R(@"\bLEDs?\b(?!.*Driver)"), "LEDs"),
        (R(@"Display|\bLCD|OLED|E-?Paper"), "Displays"),
        (R(@"MOSFET"), "MOSFETs"),
        (R(@"Transistor|\bBJT\b|Darlington"), "Transistoren"),
        (R(@"Diode|Rectifier|\bTVS\b|ESD Suppressor"), "Dioden"),
        (R(@"Potentiometer|Trimmer"), "Potentiometer & Trimmer"),
        (R(@"Resistor"), "Widerstände"),
        (R(@"Electrolytic|Polymer Capacitor"), "Elkos"),
        (R(@"Capacitor|\bMLCC\b"), "Kondensatoren"),
        (R(@"Inductor|Ferrite|Choke"), "Spulen & Induktivitäten"),
        (R(@"Crystal|Oscillator|Resonator"), "Quarze & Oszillatoren"),
        (R(@"Voltage Regulator|\bLDO|Switching Regulator|Voltage Reference"), "Spannungsregler"),
        (R(@"Operational Amplifier|Op Amp"), "Operationsverstärker"),
        (R(@"Microcontroller|\bMCU\b"), "Mikrocontroller"),
        (R(@"Logic|Shift Register|Counter|Flip ?Flop|Gate|Buffer|Line Driver|Multiplexer|Decoder|Encoder|Latch|Inverter"), "Logik-ICs"),
        (R(@"Fuse|\bPTC\b"), "Sicherungen"),
        (R(@"Relay"), "Relais"),
        (R(@"Switch"), "Schalter & Taster"),
        (R(@"Connector|Header|Terminal Block|Socket"), "Steckverbinder"),
        (R(@"Buzzer|Speaker|Transducer"), "Lautsprecher & Summer"),
        (R(@"Development Board|Evaluation|Dev(elopment)? Kit"), "Entwicklungsboards"),
        (R(@"Heat ?Sink"), "Kühlkörper"),
        (R(@"Enclosure"), "Gehäuse"),
        (R(@"Standoff|Spacer|Screw"), "Schrauben & Abstandshalter"),
        (R(@"\bWire\b|Cable"), "Kabel & Draht"),
    ];

    private static Regex R(string pattern) => new(pattern, RegexOptions.IgnoreCase | RegexOptions.Compiled);

    /// <summary>Englische Begriffe aus Mouser-Beschreibungen für deutsche Auswahlwerte.</summary>
    private static readonly Dictionary<string, string> Synonyms = new(StringComparer.OrdinalIgnoreCase)
    {
        ["N-Channel"] = "N-Kanal", ["N-Ch"] = "N-Kanal", ["P-Channel"] = "P-Kanal", ["P-Ch"] = "P-Kanal",
        ["Red"] = "Rot", ["Green"] = "Grün", ["Blue"] = "Blau", ["Yellow"] = "Gelb", ["White"] = "Weiß", ["Warm White"] = "Warmweiß",
        ["Infrared"] = "Infrarot", ["Rectifier"] = "Gleichrichter", ["Switching"] = "Schaltdiode", ["Thick Film"] = "Dickschicht",
        ["Thin Film"] = "Dünnschicht", ["Metal Film"] = "Metallschicht", ["Carbon Film"] = "Kohleschicht", ["Shielded"] = "Geschirmt",
        ["Unshielded"] = "Ungeschirmt", ["Crystal"] = "Quarz", ["Oscillator"] = "Oszillator",
    };

    // Zahl (auch "1/4") + optionaler Vorsatz + Einheit, z.B. "10K ohm", "0.1uF", "40V", "500mW", "16MHz".
    [GeneratedRegex(@"(?<![\w.,/])(\d+(?:[.,]\d+)?(?:/\d+)?)\s?(MEG|[kKMmuµμnpG])?\s?(Ohms?|OHMS?|Ω|Hz|HZ|F|H|V|A|W)(?![A-Za-z])")]
    private static partial Regex QuantityPattern();

    [GeneratedRegex(@"^(MEG|[kMmuµμnpG])?(Ω|Hz|F|H|V|A|W)$")]
    private static partial Regex UnitPattern();

    private record Quantity(double Value, string Unit);

    /// <summary>Kategorie-Vorschlag: gelernte Zuordnung, sonst Stichwortregel.</summary>
    public static int? SuggestCategory(string? mouserCategory, string? description,
        IReadOnlyCollection<Category> categories, IReadOnlyCollection<CategoryMapping> mappings)
    {
        if (!string.IsNullOrWhiteSpace(mouserCategory)
            && mappings.FirstOrDefault(m => m.MouserCategory.Equals(mouserCategory.Trim(), StringComparison.OrdinalIgnoreCase)) is { } learned
            && categories.Any(c => c.Id == learned.CategoryId))
            return learned.CategoryId;

        foreach (var text in new[] { mouserCategory, description })
        {
            if (string.IsNullOrWhiteSpace(text)) continue;
            var rule = Rules.FirstOrDefault(r => r.Pattern.IsMatch(text));
            if (rule.Category is null) continue;
            var names = StarterData.CategoryNames(rule.Category).ToList();
            var category = categories.FirstOrDefault(c => names.Any(n => c.Name.Equals(n, StringComparison.OrdinalIgnoreCase)));
            if (category is not null) return category.Id;
        }
        return null;
    }

    /// <summary>Vorschläge für Kategorie, Wert und Eigenschaften (nur Felder, die eindeutig zuzuordnen sind).</summary>
    public static MouserSuggestion Suggest(MouserPart part, IReadOnlyCollection<Category> categories,
        IReadOnlyCollection<CategoryMapping> mappings, IReadOnlyCollection<AttributeDefinition> definitions, int? currentCategoryId)
    {
        var categoryId = currentCategoryId ?? SuggestCategory(part.Category, part.Description, categories, mappings);
        var category = categories.FirstOrDefault(c => c.Id == categoryId);
        var chain = categoryId is int id ? Tree.SelfAndAncestors(categories, id).Select(i => categories.First(c => c.Id == i).Name).ToList() : [];
        var quantities = Quantities(part.Description);

        // Passive Bauteile: Wert aus der Beschreibung, Name als Gattung ("Widerstand 10kΩ" statt der Teilenummer).
        (string Category, string Unit, string Name)[] passives =
        [
            ("Widerstände", "Ω", "Widerstand"), ("Potentiometer & Trimmer", "Ω", "Potentiometer"),
            ("Elkos", "F", "Elko"), ("Kondensatoren", "F", "Kondensator"),
            ("Spulen & Induktivitäten", "H", "Spule"), ("Quarze & Oszillatoren", "Hz", "Quarz"),
        ];
        string? value = null, name = null;
        foreach (var p in passives.Where(p => StarterData.CategoryNames(p.Category).Any(chain.Contains)))
        {
            value = FormatValue(quantities, p.Unit);
            // Widerstände: manche Beschreibungen nennen den Wert ohne Einheit ("… 1% 10K").
            if (value is null && p.Unit == "Ω" && BareResistance(part.Description) is { } ohms)
                value = FormatValue([new Quantity(ohms, "Ω")], "Ω");
            if (value is not null) { name = L(p.Name); break; }
        }

        var applicable = Pinventory.Data.Attributes.For(categoryId, categories, definitions.ToList());
        var attributes = new Dictionary<int, string>();
        var text = $"{part.Description} {part.ManufacturerPartNumber} {part.Category}";

        // Zahlen: je Einheit (V, A, W, Ω …) genau eine Eigenschaft – bei mehreren die "Hauptgröße" (Sperrspannung, I_F …).
        foreach (var group in applicable.Where(d => d.Type == AttributeType.Zahl && d.Unit is not null)
                     .Select(d => (Def: d, Unit: ParseUnit(d.Unit!))).Where(x => x.Unit is not null)
                     .GroupBy(x => x.Unit!.Value.BaseUnit))
        {
            var tokens = quantities.Where(q => q.Unit == group.Key).ToList();
            if (tokens.Count == 0) continue;
            var target = group.Count() == 1 ? group.First() : group.OrderBy(x => Priority(x.Def.Name)).First();
            if (group.Count() > 1 && Priority(target.Def.Name) == int.MaxValue) continue;
            var converted = tokens[0].Value / target.Unit!.Value.Factor;
            attributes[target.Def.Id] = converted.ToString("0.###", CultureInfo.CurrentCulture);
        }

        // Auswahl: eine der Möglichkeiten (oder ihr englisches Gegenstück) kommt im Text vor – längster Treffer gewinnt.
        foreach (var def in applicable.Where(d => d.Type == AttributeType.Auswahl))
        {
            var hit = def.OptionList
                .Where(o => ContainsOption(text, o) || Synonyms.Any(s => s.Value.Equals(o, StringComparison.OrdinalIgnoreCase) && ContainsOption(text, s.Key)))
                .OrderByDescending(o => o.Length)
                .FirstOrDefault();
            if (hit is not null) attributes[def.Id] = hit;
        }

        return new MouserSuggestion(categoryId, value, attributes, name);
    }

    /// <summary>Bei mehreren Eigenschaften gleicher Einheit: die typische Nenngröße zuerst.</summary>
    private static int Priority(string name)
    {
        string[] order = ["U_R", "V_R", "U_DS", "V_DS", "U_CEO", "V_CEO", "U_Z", "V_Z", "Ausgangsspannung", "Output voltage", "Spannung", "Voltage",
            "I_F", "I_D", "I_C", "Nennstrom", "Rated current", "Ausgangsstrom", "Output current", "Strom", "Current"];
        var index = Array.FindIndex(order, o => name.Contains(o, StringComparison.OrdinalIgnoreCase));
        return index < 0 ? int.MaxValue : index;
    }

    private static bool ContainsOption(string text, string option)
    {
        var o = option.Replace(" ", "");
        if (o.Length < 2) return false;
        // Grenzen je nach Zeichenart: "74HC" passt in "SN74HC165N" (Ziffer vorn, Buchstabe hinten), nicht aber in "74HCT".
        var before = char.IsDigit(o[0]) ? @"(?<![\d.,])" : @"(?<![A-Za-z0-9])";
        var after = char.IsLetter(o[^1]) ? @"(?![A-Za-z])" : @"(?![\w])";
        var pattern = $"{before}{Regex.Escape(o)}{after}";
        return Regex.IsMatch(text.Replace(" %", "%"), pattern, RegexOptions.IgnoreCase)
               || (option.Contains(' ') && Regex.IsMatch(text, $@"(?<![\w]){Regex.Escape(option)}(?![\w])", RegexOptions.IgnoreCase));
    }

    private static List<Quantity> Quantities(string? text)
    {
        var result = new List<Quantity>();
        if (string.IsNullOrWhiteSpace(text)) return result;
        foreach (Match m in QuantityPattern().Matches(text))
        {
            var number = m.Groups[1].Value.Replace(',', '.');
            double value;
            if (number.Contains('/'))
            {
                var parts = number.Split('/');
                if (!double.TryParse(parts[0], NumberStyles.Float, CultureInfo.InvariantCulture, out var a)
                    || !double.TryParse(parts[1], NumberStyles.Float, CultureInfo.InvariantCulture, out var b) || b == 0) continue;
                value = a / b;
            }
            else if (!double.TryParse(number, NumberStyles.Float, CultureInfo.InvariantCulture, out value)) continue;

            var unit = m.Groups[3].Value.ToUpperInvariant() switch
            {
                "OHM" or "OHMS" or "Ω" => "Ω",
                "HZ" => "Hz",
                var u => u,
            };
            var prefix = m.Groups[2].Value;
            // "M" bei Ohm/Hz = Mega; bei F/H/V/A/W ebenfalls Mega (selten) – "m" ist milli.
            value *= prefix switch
            {
                "MEG" or "M" => 1e6,
                "k" or "K" => 1e3,
                "G" => 1e9,
                "m" => 1e-3,
                "u" or "µ" or "μ" => 1e-6,
                "n" => 1e-9,
                "p" => 1e-12,
                _ => 1,
            };
            result.Add(new Quantity(value, unit));
        }
        return result;
    }

    private static (string BaseUnit, double Factor)? ParseUnit(string unit)
    {
        var m = UnitPattern().Match(unit.Trim());
        if (!m.Success) return null;
        var factor = m.Groups[1].Value switch
        {
            "MEG" or "M" => 1e6,
            "k" => 1e3,
            "G" => 1e9,
            "m" => 1e-3,
            "u" or "µ" or "μ" => 1e-6,
            "n" => 1e-9,
            "p" => 1e-12,
            _ => 1,
        };
        return (m.Groups[2].Value, factor);
    }

    [GeneratedRegex(@"(?<![\w.,/])(\d+(?:[.,]\d+)?)\s?(MEG|[kKM])(?![\w%])")]
    private static partial Regex BareResistancePattern();

    /// <summary>Wert wie "10K", "4.7K" oder "1M" ohne Einheit – nur für Widerstände sinnvoll.</summary>
    private static double? BareResistance(string? text)
    {
        if (string.IsNullOrWhiteSpace(text) || BareResistancePattern().Match(text) is not { Success: true } m) return null;
        if (!double.TryParse(m.Groups[1].Value.Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out var number)) return null;
        return number * (m.Groups[2].Value is "M" or "MEG" ? 1e6 : 1e3);
    }

    /// <summary>Wert mit passendem Vorsatz, z.B. 10000 Ω → "10kΩ", 1e-7 F → "100nF", 4.7e-6 H → "4,7µH".</summary>
    private static string? FormatValue(List<Quantity> quantities, string unit)
    {
        var q = quantities.FirstOrDefault(x => x.Unit == unit);
        if (q is null || q.Value <= 0) return null;
        (double Factor, string Prefix)[] prefixes = [(1e9, "G"), (1e6, "M"), (1e3, "k"), (1, ""), (1e-3, "m"), (1e-6, "µ"), (1e-9, "n"), (1e-12, "p")];
        var (factor, prefix) = prefixes.FirstOrDefault(p => q.Value >= p.Factor * 0.9999, prefixes[^1]);
        return (q.Value / factor).ToString("0.###", CultureInfo.CurrentCulture) + prefix + unit;
    }
}
