using System.ComponentModel.DataAnnotations;

namespace Pinventory.Data;

/// <summary>Gemeinsame Basis für hierarchische Einträge (Kategorien, Lagerorte).</summary>
public interface ITreeNode
{
    int Id { get; set; }
    string Name { get; set; }
    string? Description { get; set; }
    int? ParentId { get; set; }
}

/// <summary>Kategorie, z.B. "Passive Bauelemente › Widerstände".</summary>
public class Category : ITreeNode
{
    public int Id { get; set; }

    [Required(ErrorMessage = "Name ist erforderlich.")]
    [MaxLength(100)]
    public string Name { get; set; } = "";

    [MaxLength(500)]
    public string? Description { get; set; }

    public int? ParentId { get; set; }
    public Category? Parent { get; set; }
    public List<Category> Children { get; set; } = [];

    public List<Part> Parts { get; set; } = [];

    /// <summary>Kategorie-spezifische Eigenschaften (gelten auch für alle Unterkategorien).</summary>
    public List<AttributeDefinition> Attributes { get; set; } = [];
}

/// <summary>Art eines Lagerorts – bestimmt die Beschriftung ("Regal 1 · Ebene 2 · Box 3") und die Regalansicht.</summary>
public enum LocationKind
{
    Ort = 0,
    Regal = 1,
    Ebene = 2,
    Box = 3,
    Fach = 4,
}

/// <summary>
/// Lagerort, z.B. "Regal 1 › Ebene 2 › Box 3". Mit Nummern auf allen Ebenen ergibt sich die Lagernummer "1-02-03".
/// </summary>
public class StorageLocation : ITreeNode
{
    public int Id { get; set; }

    public LocationKind Kind { get; set; }

    /// <summary>Nummer innerhalb der übergeordneten Ebene (Regal 1, Ebene 2, Box 3 …).</summary>
    [Range(0, 999, ErrorMessage = "Nummer zwischen 0 und 999.")]
    public int? Number { get; set; }

    [Required(ErrorMessage = "Name ist erforderlich.")]
    [MaxLength(100)]
    public string Name { get; set; } = "";

    [MaxLength(500)]
    public string? Description { get; set; }

    public int? ParentId { get; set; }
    public StorageLocation? Parent { get; set; }
    public List<StorageLocation> Children { get; set; } = [];

    /// <summary>
    /// Stellplatz einer Box auf ihrer Ebene. Boxen mit demselben Stellplatz stehen übereinander (Stapel, kleinste Nummer unten);
    /// ohne Stellplatz steht die Box für sich. Ändert die Lagernummer nicht.
    /// </summary>
    [Range(1, 99, ErrorMessage = "Stellplatz zwischen 1 und 99.")]
    public int? Slot { get; set; }

    /// <summary>Box-Typ mit der Fach-Aufteilung; die Fächer sind Unterorte der Art <see cref="LocationKind.Fach"/>.</summary>
    public int? BoxTypeId { get; set; }
    public BoxType? BoxType { get; set; }

    public List<StockItem> Stock { get; set; } = [];
}

/// <summary>Vorlage für eine Box mit ihrer Fach-Aufteilung, z.B. "Sortimentskasten 4×6".</summary>
public class BoxType
{
    public int Id { get; set; }

    [Required(ErrorMessage = "Name ist erforderlich.")]
    [MaxLength(100)]
    public string Name { get; set; } = "";

    [MaxLength(500)]
    public string? Description { get; set; }

    /// <summary>Raster der Fächer, siehe <see cref="BoxLayout"/> – z.B. "1,1,2/3,4,5".</summary>
    [MaxLength(4000)]
    public string Layout { get; set; } = "1";

    public List<StorageLocation> Boxes { get; set; } = [];
}

public enum MountingType
{
    SMD = 0,
    THT = 1,
    Sonstige = 2,
}

/// <summary>Bauform / Gehäuse, z.B. "0805" (SMD, Chip) oder "TO-220" (THT, TO).</summary>
public class Package
{
    public int Id { get; set; }

    [Required(ErrorMessage = "Name ist erforderlich.")]
    [MaxLength(50)]
    public string Name { get; set; } = "";

    public MountingType Mounting { get; set; }

    /// <summary>Gruppe zum Sortieren und Filtern, z.B. "Chip", "SOT", "DIP".</summary>
    [MaxLength(50)]
    public string? Group { get; set; }

    /// <summary>z.B. Maße oder Alternativnamen ("2,0 × 1,25 mm · metrisch 2012").</summary>
    [MaxLength(200)]
    public string? Description { get; set; }

    /// <summary>Reihenfolge innerhalb der Gruppe (z.B. 0402 vor 0603 vor 0805).</summary>
    public int SortOrder { get; set; }

    public List<PartVariant> Variants { get; set; } = [];
}

public enum AttributeType
{
    Text = 0,
    Zahl = 1,
    Auswahl = 2,
}

/// <summary>Eigenschaft einer Kategorie, z.B. "Vorwärtsspannung" in V bei Dioden.</summary>
public class AttributeDefinition
{
    public int Id { get; set; }

    public int CategoryId { get; set; }
    public Category? Category { get; set; }

    [Required(ErrorMessage = "Name ist erforderlich.")]
    [MaxLength(100)]
    public string Name { get; set; } = "";

    /// <summary>Einheit für Zahlen, z.B. "V", "mA", "mΩ".</summary>
    [MaxLength(20)]
    public string? Unit { get; set; }

    public AttributeType Type { get; set; }

    /// <summary>Auswahlmöglichkeiten, durch ";" getrennt (nur bei Typ Auswahl).</summary>
    [MaxLength(1000)]
    public string? Options { get; set; }

    public int SortOrder { get; set; }

    public List<PartAttributeValue> Values { get; set; } = [];

    public IEnumerable<string> OptionList =>
        (Options ?? "").Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
}

/// <summary>Wert einer Eigenschaft für ein Bauteil. Zahlen werden invariant gespeichert ("0.7").</summary>
public class PartAttributeValue
{
    public int Id { get; set; }

    public int PartId { get; set; }
    public Part? Part { get; set; }

    public int AttributeDefinitionId { get; set; }
    public AttributeDefinition? AttributeDefinition { get; set; }

    [MaxLength(200)]
    public string Value { get; set; } = "";
}

/// <summary>Gemeinsame Zeitstempel – werden beim Speichern automatisch gesetzt.</summary>
public interface ITimestamped
{
    DateTime CreatedAt { get; set; }
    DateTime UpdatedAt { get; set; }
}

/// <summary>
/// Ein Bauteil, z.B. "74HC165" oder "Widerstand 10kΩ" – unabhängig von Bauform und Lagerort.
/// Die konkreten Ausführungen (Bauform, Hersteller, Teilenummer) stehen in <see cref="Variants"/>.
/// </summary>
public class Part : ITimestamped
{
    public int Id { get; set; }

    [Required(ErrorMessage = "Name ist erforderlich.")]
    [MaxLength(200)]
    public string Name { get; set; } = "";

    [MaxLength(1000)]
    public string? Description { get; set; }

    /// <summary>Elektrischer Wert, z.B. "10kΩ", "100nF", "5V".</summary>
    [MaxLength(50)]
    public string? Value { get; set; }

    [MaxLength(4000)]
    public string? Notes { get; set; }

    public int? CategoryId { get; set; }
    public Category? Category { get; set; }

    public List<PartAttributeValue> Attributes { get; set; } = [];
    public List<PartVariant> Variants { get; set; } = [];

    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
}

/// <summary>
/// Ausführung eines Bauteils: eine Bauform mit Hersteller und Teilenummer,
/// z.B. 74HC165 als "SN74HC165N" (DIP-16) oder "SN74HC165D" (SOIC-16).
/// </summary>
public class PartVariant : ITimestamped
{
    public int Id { get; set; }

    public int PartId { get; set; }
    public Part? Part { get; set; }

    public int? PackageId { get; set; }
    public Package? Package { get; set; }

    [MaxLength(100)]
    public string? Manufacturer { get; set; }

    /// <summary>Hersteller-Teilenummer (MPN).</summary>
    [MaxLength(100)]
    public string? PartNumber { get; set; }

    /// <summary>Mouser-Bestellnummer, z.B. "595-SN74HC165N".</summary>
    [MaxLength(100)]
    public string? MouserPartNumber { get; set; }

    [MaxLength(500)]
    [Url(ErrorMessage = "Bitte eine gültige URL angeben.")]
    public string? DatasheetUrl { get; set; }

    /// <summary>Lokal gespeichertes Datenblatt (relativ zum Dateiordner), z.B. "v12/datenblatt.pdf".</summary>
    [MaxLength(300)]
    public string? DatasheetFile { get; set; }

    /// <summary>Lokal gespeichertes Produktbild (relativ zum Dateiordner).</summary>
    [MaxLength(300)]
    public string? ImageFile { get; set; }

    /// <summary>Zuletzt bei Mouser abgerufene Angaben (Bestand, Lieferzeit, Status …).</summary>
    public MouserInfo? Mouser { get; set; }

    /// <summary>Unter dieser Gesamtmenge (alle Lagerorte) wird die Ausführung als "nachbestellen" markiert. 0 = keine Warnung.</summary>
    [Range(0, int.MaxValue, ErrorMessage = "Mindestbestand darf nicht negativ sein.")]
    public int MinQuantity { get; set; }

    public List<StockItem> Stock { get; set; } = [];

    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }

    public int TotalQuantity => Stock.Sum(s => s.Quantity);
    public bool IsLowStock => MinQuantity > 0 && TotalQuantity < MinQuantity;
}

/// <summary>Bestand einer Ausführung an einem Lagerort.</summary>
public class StockItem : ITimestamped
{
    public int Id { get; set; }

    public int PartVariantId { get; set; }
    public PartVariant? PartVariant { get; set; }

    public int? StorageLocationId { get; set; }
    public StorageLocation? StorageLocation { get; set; }

    [Range(0, int.MaxValue, ErrorMessage = "Menge darf nicht negativ sein.")]
    public int Quantity { get; set; }

    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
}
public enum MovementType
{
    Zugang = 0,
    Entnahme = 1,
    Umbuchung = 2,
    Korrektur = 3,
}

/// <summary>Eine Buchung im Lager: Zugang, Entnahme oder Umbuchung zwischen Lagerorten.</summary>
public class StockMovement
{
    public int Id { get; set; }

    public int PartVariantId { get; set; }
    public PartVariant? PartVariant { get; set; }

    public int? FromLocationId { get; set; }
    public StorageLocation? FromLocation { get; set; }

    public int? ToLocationId { get; set; }
    public StorageLocation? ToLocation { get; set; }

    /// <summary>Immer positiv; die Richtung ergibt sich aus Typ bzw. Von/Nach.</summary>
    public int Quantity { get; set; }

    public MovementType Type { get; set; }

    [MaxLength(200)]
    public string? Note { get; set; }

    public DateTime CreatedAt { get; set; }
}
/// <summary>Angaben von Mouser zu einer Ausführung – Stand <see cref="CheckedAt"/>.</summary>
public class MouserInfo
{
    [MaxLength(200)] public string? Category { get; set; }
    [MaxLength(500)] public string? ProductUrl { get; set; }
    [MaxLength(500)] public string? ImageUrl { get; set; }
    [MaxLength(100)] public string? LifecycleStatus { get; set; }
    [MaxLength(100)] public string? SuggestedReplacement { get; set; }
    [MaxLength(100)] public string? RohsStatus { get; set; }
    public int? MinOrderQuantity { get; set; }
    public int? OrderMultiple { get; set; }
    [MaxLength(100)] public string? Packaging { get; set; }
    public int? StandardPackQuantity { get; set; }

    /// <summary>Lagerbestand bei Mouser.</summary>
    public int? InStock { get; set; }
    [MaxLength(100)] public string? LeadTime { get; set; }

    /// <summary>Bestellte Mengen mit Liefertermin, z.B. "9.000 am 01.12.2026; 4.000 am 14.12.2026".</summary>
    [MaxLength(500)] public string? OnOrder { get; set; }
    public decimal? UnitWeightKg { get; set; }
    [MaxLength(100)] public string? CountryOfOrigin { get; set; }

    /// <summary>Zolltarif- und Exportnummern, z.B. "TARIC 8542319000 · ECCN EAR99".</summary>
    [MaxLength(500)] public string? Compliance { get; set; }
    [MaxLength(10)] public string? Currency { get; set; }
    public DateTime? CheckedAt { get; set; }

    public bool IsObsolete => LifecycleStatus is { } s && (s.Contains("Obsolete", StringComparison.OrdinalIgnoreCase)
        || s.Contains("End of Life", StringComparison.OrdinalIgnoreCase) || s.Contains("Not Recommended", StringComparison.OrdinalIgnoreCase));
}

/// <summary>Ein Preis aus einer Mouser-Preisstaffel zu einem Zeitpunkt – daraus entsteht der Preisverlauf.</summary>
public class PriceSnapshot
{
    public int Id { get; set; }
    public int PartVariantId { get; set; }
    public PartVariant? PartVariant { get; set; }

    /// <summary>Ab dieser Stückzahl gilt der Preis (1, 10, 100 …).</summary>
    public int BreakQuantity { get; set; }
    public decimal Price { get; set; }
    [MaxLength(10)] public string? Currency { get; set; }
    public DateTime CapturedAt { get; set; }
}

/// <summary>Gelernte Zuordnung einer Mouser-Kategorie ("Counter Shift Registers") zu einer eigenen Kategorie.</summary>
public class CategoryMapping
{
    public int Id { get; set; }
    [Required, MaxLength(200)] public string MouserCategory { get; set; } = "";
    public int CategoryId { get; set; }
    public Category? Category { get; set; }
}
public enum ProjectStatus
{
    Planung = 0,
    Beschaffung = 1,
    Aufbau = 2,
    Fertig = 3,
    Archiviert = 4,
}

/// <summary>Ein Projekt (z.B. eine Platine) mit Stückliste.</summary>
public class Project : ITimestamped
{
    public int Id { get; set; }

    [Required(ErrorMessage = "Name ist erforderlich.")]
    [MaxLength(200)]
    public string Name { get; set; } = "";

    [MaxLength(2000)]
    public string? Description { get; set; }

    public ProjectStatus Status { get; set; }

    /// <summary>Wie oft wird gebaut (Anzahl Platinen) – multipliziert die Mengen der Stückliste.</summary>
    [Range(1, 100000)]
    public int BuildQuantity { get; set; } = 1;

    /// <summary>Lagerort für die kommissionierten Teile (z.B. eine Box im Projektlager).</summary>
    public int? StorageLocationId { get; set; }
    public StorageLocation? StorageLocation { get; set; }

    public List<ProjectItem> Items { get; set; } = [];

    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
}

/// <summary>
/// Position der Stückliste: verweist auf ein Bauteil (optional auf eine bestimmte Ausführung) –
/// oder beschreibt ein Teil, das es im Lager noch nicht gibt (z.B. aus einer importierten BOM).
/// </summary>
public class ProjectItem
{
    public int Id { get; set; }

    public int ProjectId { get; set; }
    public Project? Project { get; set; }

    public int? PartId { get; set; }
    public Part? Part { get; set; }

    public int? PartVariantId { get; set; }
    public PartVariant? PartVariant { get; set; }

    /// <summary>Menge je Platine.</summary>
    [Range(0, 1000000)]
    public int Quantity { get; set; } = 1;

    /// <summary>Bestückungsreferenzen, z.B. "R1, R2, R7".</summary>
    [MaxLength(2000)]
    public string? References { get; set; }

    // Beschreibung für Positionen ohne Lagerbezug (bzw. Angaben aus der BOM).
    [MaxLength(200)] public string? Name { get; set; }
    [MaxLength(50)] public string? Value { get; set; }
    [MaxLength(100)] public string? Footprint { get; set; }
    [MaxLength(100)] public string? Manufacturer { get; set; }
    [MaxLength(100)] public string? PartNumber { get; set; }
    [MaxLength(100)] public string? MouserPartNumber { get; set; }
    [MaxLength(50)] public string? LcscPartNumber { get; set; }
    [MaxLength(500)] public string? Note { get; set; }

    public int SortOrder { get; set; }
}