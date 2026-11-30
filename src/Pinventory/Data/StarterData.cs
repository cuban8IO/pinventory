using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;

namespace Pinventory.Data;

/// <summary>
/// Startdaten (Kategorien, Eigenschaften, Bauformen) in Deutsch und Englisch. Die Migrationen legen sie deutsch an;
/// <see cref="TranslateAsync"/> stellt sie auf die andere Sprache um – aber nur Einträge, die noch unverändert sind.
/// </summary>
public static partial class StarterData
{
    public static readonly (string De, string En)[] Categories =
    [
        ("Passive Bauelemente", "Passive components"),
        ("Widerstände", "Resistors"),
        ("Kondensatoren", "Capacitors"),
        ("Elkos", "Electrolytic capacitors"),
        ("Spulen & Induktivitäten", "Inductors"),
        ("Potentiometer & Trimmer", "Potentiometers & trimmers"),
        ("Quarze & Oszillatoren", "Crystals & oscillators"),
        ("Halbleiter", "Semiconductors"),
        ("Dioden", "Diodes"),
        ("Z-Dioden", "Zener diodes"),
        ("Transistoren", "Transistors"),
        ("Spannungsregler", "Voltage regulators"),
        ("Operationsverstärker", "Operational amplifiers"),
        ("Logik-ICs", "Logic ICs"),
        ("Mikrocontroller", "Microcontrollers"),
        ("Optoelektronik", "Optoelectronics"),
        ("Optokoppler", "Optocouplers"),
        ("Fotodioden & -transistoren", "Photodiodes & phototransistors"),
        ("Elektromechanik", "Electromechanical"),
        ("Steckverbinder", "Connectors"),
        ("Schalter & Taster", "Switches & buttons"),
        ("Relais", "Relays"),
        ("Sicherungen", "Fuses"),
        ("Lautsprecher & Summer", "Speakers & buzzers"),
        ("Module & Boards", "Modules & boards"),
        ("Entwicklungsboards", "Development boards"),
        ("Sensormodule", "Sensor modules"),
        ("Funkmodule", "Wireless modules"),
        ("Stromversorgungsmodule", "Power supply modules"),
        ("Kabel & Draht", "Cables & wire"),
        ("Mechanik & Zubehör", "Mechanical & accessories"),
        ("Schrauben & Abstandshalter", "Screws & standoffs"),
        ("Gehäuse", "Enclosures"),
        ("Kühlkörper", "Heat sinks"),
        ("Sonstiges", "Miscellaneous"),
    ];

    /// <summary>Gattungsnamen für passive Bauteile (Name bei der Mouser-Übernahme) in beiden Sprachen.</summary>
    public static readonly (string De, string En)[] GenericNames =
    [
        ("Widerstand", "Resistor"), ("Kondensator", "Capacitor"), ("Elko", "Electrolytic capacitor"),
        ("Spule", "Inductor"), ("Quarz", "Crystal"), ("Potentiometer", "Potentiometer"),
    ];

    /// <summary>Der Name und – falls es ein Gattungsname ist – sein Gegenstück in der anderen Sprache.</summary>
    public static IEnumerable<string> NameVariants(string name)
    {
        yield return name;
        foreach (var (de, en) in GenericNames)
        {
            if (name.Equals(de, StringComparison.OrdinalIgnoreCase) && de != en) yield return en;
            if (name.Equals(en, StringComparison.OrdinalIgnoreCase) && de != en) yield return de;
        }
    }

    /// <summary>Beide Namen einer Startkategorie, z.B. "Widerstände" → ("Widerstände", "Resistors").</summary>
    public static IEnumerable<string> CategoryNames(string german) =>
        Categories.FirstOrDefault(c => c.De == german) is { De: not null } c ? [c.De, c.En] : [german];

    // ---- Eigenschaften: Kategorie, Name, Einheit, Auswahl (je Sprache) ----

    private record Attr(string Category, string NameDe, string NameEn, string? OptionsDe = null, string? OptionsEn = null,
        string? UnitDe = null, string? UnitEn = null);

    private static readonly Attr[] Attributes =
    [
        new("Widerstände", "Toleranz", "Tolerance", "0,1 %;0,5 %;1 %;2 %;5 %;10 %", "0.1 %;0.5 %;1 %;2 %;5 %;10 %"),
        new("Widerstände", "Leistung", "Power"),
        new("Widerstände", "Technologie", "Technology", "Kohleschicht;Metallschicht;Dickschicht;Dünnschicht;Drahtwiderstand;Metalloxid",
            "Carbon film;Metal film;Thick film;Thin film;Wirewound;Metal oxide"),
        new("Kondensatoren", "Spannung", "Voltage"),
        new("Kondensatoren", "Dielektrikum", "Dielectric", "C0G/NP0;X7R;X5R;Y5V;Folie (MKS/MKT);Folie (MKP);Tantal;Glimmer",
            "C0G/NP0;X7R;X5R;Y5V;Film (MKS/MKT);Film (MKP);Tantalum;Mica"),
        new("Kondensatoren", "Toleranz", "Tolerance"),
        new("Elkos", "Spannung", "Voltage"),
        new("Elkos", "Max. Temperatur", "Max. temperature"),
        new("Elkos", "Low-ESR", "Low ESR", "Ja;Nein", "Yes;No"),
        new("Elkos", "Durchmesser", "Diameter"),
        new("Spulen & Induktivitäten", "Nennstrom", "Rated current"),
        new("Spulen & Induktivitäten", "Sättigungsstrom", "Saturation current"),
        new("Spulen & Induktivitäten", "Bauart", "Construction", "Geschirmt;Ungeschirmt;Ringkern;Ferritperle", "Shielded;Unshielded;Toroidal;Ferrite bead"),
        new("Potentiometer & Trimmer", "Kennlinie", "Taper", "linear (B);logarithmisch (A);invers log. (C)", "linear (B);logarithmic (A);reverse log. (C)"),
        new("Potentiometer & Trimmer", "Bauart", "Type", "Drehpoti;Schiebepoti;Trimmer;Spindeltrimmer", "Rotary;Slide;Trimmer;Multi-turn trimmer"),
        new("Potentiometer & Trimmer", "Leistung", "Power"),
        new("Quarze & Oszillatoren", "Frequenz", "Frequency"),
        new("Quarze & Oszillatoren", "Lastkapazität", "Load capacitance"),
        new("Quarze & Oszillatoren", "Typ", "Type", "Quarz;Oszillator;Keramikresonator", "Crystal;Oscillator;Ceramic resonator"),
        new("Dioden", "Typ", "Type", "Gleichrichter;Schottky;Schaltdiode;Fast Recovery;TVS;Brückengleichrichter",
            "Rectifier;Schottky;Switching;Fast recovery;TVS;Bridge rectifier"),
        new("Dioden", "Sperrspannung U_R", "Reverse voltage V_R"),
        new("Dioden", "Durchlassstrom I_F", "Forward current I_F"),
        new("Dioden", "Vorwärtsspannung U_F", "Forward voltage V_F"),
        new("Dioden", "Sperrverzug t_rr", "Reverse recovery t_rr"),
        new("Z-Dioden", "Z-Spannung U_Z", "Zener voltage V_Z"),
        new("Z-Dioden", "Leistung", "Power"),
        new("Z-Dioden", "Toleranz", "Tolerance"),
        new("Transistoren", "Typ", "Type"),
        new("Transistoren", "U_CEO", "V_CEO"),
        new("MOSFETs", "Typ", "Type", "N-Kanal;P-Kanal", "N-channel;P-channel"),
        new("MOSFETs", "U_DS", "V_DS"),
        new("MOSFETs", "U_GS(th)", "V_GS(th)"),
        new("MOSFETs", "Logic-Level", "Logic level", "Ja;Nein", "Yes;No"),
        new("Spannungsregler", "Typ", "Type", "Linear fest;Linear einstellbar;LDO;Schaltregler Buck;Schaltregler Boost;Buck-Boost;Referenz",
            "Linear fixed;Linear adjustable;LDO;Switching buck;Switching boost;Buck-boost;Reference"),
        new("Spannungsregler", "Ausgangsspannung", "Output voltage"),
        new("Spannungsregler", "Max. Eingangsspannung", "Max. input voltage"),
        new("Spannungsregler", "Ausgangsstrom", "Output current"),
        new("Operationsverstärker", "Kanäle", "Channels"),
        new("Operationsverstärker", "Versorgung", "Supply"),
        new("Operationsverstärker", "Rail-to-Rail", "Rail-to-rail", "Nein;Eingang;Ausgang;Ein- und Ausgang", "No;Input;Output;Input and output"),
        new("Logik-ICs", "Familie", "Family"),
        new("Logik-ICs", "Funktion", "Function"),
        new("Mikrocontroller", "Architektur", "Architecture"),
        new("Mikrocontroller", "Takt", "Clock"),
        new("Mikrocontroller", "Versorgung", "Supply"),
        new("LEDs", "Farbe", "Color", "Rot;Grün;Blau;Gelb;Orange;Weiß;Warmweiß;RGB;Infrarot;UV",
            "Red;Green;Blue;Yellow;Orange;White;Warm white;RGB;Infrared;UV"),
        new("LEDs", "Vorwärtsspannung U_F", "Forward voltage V_F"),
        new("LEDs", "Strom I_F", "Current I_F"),
        new("LEDs", "Helligkeit", "Brightness"),
        new("LEDs", "Abstrahlwinkel", "Viewing angle"),
        new("Displays", "Typ", "Type", "LCD Zeichen;LCD Grafik;OLED;TFT;7-Segment;E-Paper", "Character LCD;Graphic LCD;OLED;TFT;7-segment;E-paper"),
        new("Displays", "Auflösung", "Resolution"),
        new("Displays", "Diagonale", "Diagonal", UnitDe: "Zoll", UnitEn: "in"),
        new("Displays", "Schnittstelle", "Interface"),
        new("Optokoppler", "Ausgang", "Output", "Transistor;Darlington;Triac;Logik;MOSFET", "Transistor;Darlington;Triac;Logic;MOSFET"),
        new("Optokoppler", "Isolationsspannung", "Isolation voltage"),
        new("Steckverbinder", "Rastermaß", "Pitch", "1,0 mm;1,25 mm;1,27 mm;2,0 mm;2,5 mm;2,54 mm;3,5 mm;3,81 mm;5,0 mm;5,08 mm",
            "1.0 mm;1.25 mm;1.27 mm;2.0 mm;2.5 mm;2.54 mm;3.5 mm;3.81 mm;5.0 mm;5.08 mm"),
        new("Steckverbinder", "Polzahl", "Pins"),
        new("Steckverbinder", "Reihen", "Rows"),
        new("Steckverbinder", "Art", "Gender", "Stecker;Buchse;Klemme", "Male;Female;Terminal"),
        new("Schalter & Taster", "Typ", "Type", "Taster;Kippschalter;Schiebeschalter;DIP-Schalter;Drehschalter;Mikroschalter",
            "Push button;Toggle switch;Slide switch;DIP switch;Rotary switch;Micro switch"),
        new("Schalter & Taster", "Kontakte", "Contacts", "1x Ein;1x Um;2x Um;Öffner", "SPST-NO;SPDT;DPDT;SPST-NC"),
        new("Schalter & Taster", "Max. Strom", "Max. current"),
        new("Relais", "Spulenspannung", "Coil voltage"),
        new("Relais", "Kontakte", "Contacts", "1x Schließer;1x Um;2x Um", "SPST-NO;SPDT;DPDT"),
        new("Relais", "Schaltstrom", "Switching current"),
        new("Relais", "Schaltspannung", "Switching voltage"),
        new("Sicherungen", "Nennstrom", "Rated current"),
        new("Sicherungen", "Charakteristik", "Characteristic",
            "superflink (FF);flink (F);mittelträge (M);träge (T);superträge (TT);rückstellend (PTC)",
            "very fast (FF);fast (F);medium (M);slow (T);very slow (TT);resettable (PTC)"),
        new("Sicherungen", "Nennspannung", "Rated voltage"),
        new("Kabel & Draht", "Querschnitt", "Cross-section"),
        new("Kabel & Draht", "Typ", "Type", "Litze;Massiv;Flachband;Abgeschirmt", "Stranded;Solid;Ribbon;Shielded"),
        new("Kabel & Draht", "Farbe", "Color"),
        new("Kabel & Draht", "Länge", "Length"),
    ];

    // ---- Bauformen: Name und Gruppe, falls sie sich unterscheiden; Beschreibungen über Wortregeln ----

    private static readonly (string De, string En)[] PackageNames =
    [
        ("Tantal A", "Tantalum A"), ("Tantal B", "Tantalum B"), ("Tantal C", "Tantalum C"), ("Tantal D", "Tantalum D"),
        ("SMD-Elko 4×5,4", "SMD electrolytic 4×5.4"), ("SMD-Elko 5×5,4", "SMD electrolytic 5×5.4"),
        ("SMD-Elko 6,3×5,4", "SMD electrolytic 6.3×5.4"), ("SMD-Elko 6,3×7,7", "SMD electrolytic 6.3×7.7"),
        ("SMD-Elko 8×10", "SMD electrolytic 8×10"), ("SMD-Elko 10×10", "SMD electrolytic 10×10"),
        ("Quarz 2016", "Crystal 2016"), ("Quarz 3225", "Crystal 3225"), ("Quarz 5032", "Crystal 5032"), ("Quarz 2×6", "Crystal 2×6"),
        ("Radial RM 2,0", "Radial 2.0 mm"), ("Radial RM 2,5", "Radial 2.5 mm"), ("Radial RM 3,5", "Radial 3.5 mm"),
        ("Radial RM 5,0", "Radial 5.0 mm"), ("Radial RM 7,5", "Radial 7.5 mm"),
        ("6,3×32 mm", "6.3×32 mm"), ("KFZ Mini", "Blade Mini"), ("KFZ Standard", "Blade Standard"), ("Modul", "Module"),
    ];

    private static readonly (string De, string En)[] PackageGroups =
    [
        ("Tantal", "Tantalum"), ("Elko SMD", "SMD electrolytic"), ("Quarz SMD", "Crystal SMD"), ("Quarz THT", "Crystal THT"),
        ("Sicherung", "Fuse"), ("Sonstige", "Other"),
    ];

    /// <summary>Wortregeln für die Bauform-Beschreibungen (Reihenfolge zählt).</summary>
    private static readonly (string De, string En)[] DescriptionWords =
    [
        ("Feinsicherung (Glas/Keramik)", "glass/ceramic fuse"), ("Feinsicherung", "glass fuse"),
        ("Kleinstsicherung, radial", "subminiature fuse, radial"), ("Flachsicherung", "blade fuse"),
        ("Breakout-Board / fertiges Modul", "breakout board / ready-made module"),
        ("HC-49 für SMD-Montage", "HC-49 for SMD mounting"), ("zylindrisch, z.B. Uhrenquarz", "cylindrical, e.g. watch crystal"),
        ("Standardhöhe", "standard height"), ("niedrige Bauform", "low profile"),
        ("Pins + Kühlfahne", "pins + tab"), ("mit Kühlfahne", "with tab"), ("Kleinsignal", "small signal"),
        ("mittlere Leistung", "medium power"), ("hohe Leistung", "high power"), ("isoliert", "isolated"), ("Metallgehäuse", "metal can"),
        ("Rastermaß", "pitch"), ("Raster", "pitch"), ("metrisch", "metric"), ("breit", "wide"), ("Höhe", "height"), ("flach", "flat"),
        ("oft RGB", "often RGB"), ("Glas", "glass"), ("Widerstand", "resistor"), ("z.B.", "e.g."), (" oder ", " or "), ("Pins", "pins"),
    ];

    [GeneratedRegex(@"(?<=\d),(?=\d)")]
    private static partial Regex DecimalComma();

    private static string DescriptionToEnglish(string german)
    {
        var text = german;
        foreach (var (de, en) in DescriptionWords) text = text.Replace(de, en);
        return DecimalComma().Replace(text, ".");
    }

    /// <summary>
    /// Stellt die unveränderten Startdaten auf Englisch ("en") oder Deutsch ("de") um.
    /// Gespeicherte Auswahlwerte bei Bauteilen werden mit übersetzt. Liefert die Zahl der geänderten Einträge.
    /// </summary>
    public static async Task<int> TranslateAsync(PinventoryDbContext db, string language)
    {
        var toEnglish = language == "en";
        string From((string De, string En) p) => toEnglish ? p.De : p.En;
        string To((string De, string En) p) => toEnglish ? p.En : p.De;
        var changes = 0;

        // Kategorien
        var categories = await db.Categories.ToListAsync();
        foreach (var pair in Categories)
            foreach (var c in categories.Where(c => c.Name == From(pair)))
            {
                c.Name = To(pair);
                changes++;
            }

        // Eigenschaften (je Kategorie, die einen der beiden Startnamen trägt)
        var definitions = await db.AttributeDefinitions.ToListAsync();
        foreach (var a in Attributes)
        {
            var categoryIds = categories.Where(c => CategoryNames(a.Category).Contains(c.Name)).Select(c => c.Id).ToHashSet();
            var namePair = (a.NameDe, a.NameEn);
            foreach (var d in definitions.Where(d => d.CategoryId is int id && categoryIds.Contains(id) && d.Name == From(namePair)))
            {
                d.Name = To(namePair);
                changes++;
                if (a.UnitDe is not null && d.Unit == (toEnglish ? a.UnitDe : a.UnitEn)) d.Unit = toEnglish ? a.UnitEn : a.UnitDe;
                if (a.OptionsDe is null || a.OptionsEn is null) continue;
                var fromOptions = (toEnglish ? a.OptionsDe : a.OptionsEn).Split(';');
                var toOptions = (toEnglish ? a.OptionsEn : a.OptionsDe).Split(';');
                if (d.Options != string.Join(";", fromOptions)) continue;
                d.Options = string.Join(";", toOptions);
                for (var i = 0; i < fromOptions.Length; i++)
                {
                    if (fromOptions[i] == toOptions[i]) continue;
                    changes += await db.PartAttributeValues
                        .Where(v => v.AttributeDefinitionId == d.Id && v.Value == fromOptions[i])
                        .ExecuteUpdateAsync(s => s.SetProperty(v => v.Value, toOptions[i]));
                }
            }
        }

        // Bauformen
        var packages = await db.Packages.ToListAsync();
        foreach (var p in packages)
        {
            foreach (var pair in PackageNames.Where(pair => p.Name == From(pair))) { p.Name = To(pair); changes++; }
            foreach (var pair in PackageGroups.Where(pair => p.Group == From(pair))) { p.Group = To(pair); changes++; }
        }
        foreach (var (_, _, items) in PackageSeed)
            foreach (var (_, description) in items)
            {
                var pair = (description, DescriptionToEnglish(description));
                if (pair.Item1 == pair.Item2) continue;
                foreach (var p in packages.Where(p => p.Description == From(pair))) { p.Description = To(pair); changes++; }
            }

        await db.SaveChangesAsync();
        return changes;
    }

    /// <summary>Beschreibungen der Start-Bauformen (wie in der Migration "PackagesAndAttributes").</summary>
    private static readonly (int Mounting, string Group, (string Name, string Description)[] Items)[] PackageSeed =
        Migrations.PackagesAndAttributes.PackageSeed;
}
