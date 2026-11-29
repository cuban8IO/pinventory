using System.Text.RegularExpressions;
using Pinventory.Data;

namespace Pinventory.Services;

/// <summary>
/// Ordnet einem Mouser-Treffer eine der eigenen Bauformen zu – anhand der Gehäuse-Angabe oder der Beschreibung.
/// Gängige Alternativnamen (PDIP-16, SO-8, TO-220-3, SC-70 …) werden vorher vereinheitlicht.
/// </summary>
public static partial class PackageMatcher
{
    private static readonly (Regex Pattern, string Replacement)[] Aliases =
    [
        // Fehlenden Bindestrich ergänzen: TSSOP16 → TSSOP-16, SOT23 → SOT-23, TO220 → TO-220.
        (new Regex(@"\b(TSSOP|SSOP|MSOP|SOIC|LQFP|TQFP|DIP|SOT|SOD|TO)(\d)", RegexOptions.IgnoreCase), "$1-$2"),
        // QFN/DFN-Varianten der Hersteller (DHVQFN16, VQFN-20, WDFN8 …) auf die Grundform abbilden.
        (new Regex(@"\b[A-Z]*QFN-?(\d+)\b", RegexOptions.IgnoreCase), "QFN-$1"),
        (new Regex(@"\b[A-Z]*DFN-?(\d+)\b", RegexOptions.IgnoreCase), "DFN-$1"),
        (new Regex(@"\bPDIP-?(\d+)\b", RegexOptions.IgnoreCase), "DIP-$1"),
        (new Regex(@"\bSOIC-?(\d+)\b", RegexOptions.IgnoreCase), "SOIC-$1"),
        (new Regex(@"\bSO-?(\d+)\b", RegexOptions.IgnoreCase), "SOIC-$1"),
        (new Regex(@"\b(TO-220|TO-92|TO-247|TO-126)-3\b", RegexOptions.IgnoreCase), "$1"),
        (new Regex(@"\bTO-220AB\b", RegexOptions.IgnoreCase), "TO-220"),
        (new Regex(@"\b(TO-252(-3)?|DPAK)\b", RegexOptions.IgnoreCase), "TO-252"),
        (new Regex(@"\b(TO-263(-3)?|D2PAK|D²PAK)\b", RegexOptions.IgnoreCase), "TO-263"),
        (new Regex(@"\bSOT-23-3\b", RegexOptions.IgnoreCase), "SOT-23"),
        (new Regex(@"\bSC-70-6\b", RegexOptions.IgnoreCase), "SOT-363"),
        (new Regex(@"\bSC-70\b", RegexOptions.IgnoreCase), "SOT-323"),
        (new Regex(@"\bDO-214AC\b", RegexOptions.IgnoreCase), "SMA"),
        (new Regex(@"\bDO-214AA\b", RegexOptions.IgnoreCase), "SMB"),
        (new Regex(@"\bDO-214AB\b", RegexOptions.IgnoreCase), "SMC"),
        (new Regex(@"\bSOD-80\b", RegexOptions.IgnoreCase), "MiniMELF"),
    ];

    /// <summary>Liefert die passende Bauform oder null.</summary>
    public static Package? Find(IReadOnlyCollection<Package> packages, MouserPart part)
    {
        // 1. Ausdrückliche Gehäuse-Angaben, 2. Beschreibung,
        // 3. Dateiname des Produktbilds – Mouser benennt Bilder oft nach dem Gehäuse ("ITP_TI_PDIP-16_N_t.jpg").
        var sources = part.Attributes
            .Where(a => a.Key.Contains("Package", StringComparison.OrdinalIgnoreCase)
                     || a.Key.Contains("Case", StringComparison.OrdinalIgnoreCase)
                     || a.Key.Contains("Gehäuse", StringComparison.OrdinalIgnoreCase))
            .Select(a => a.Value)
            .Append(part.Description)
            .Append(ImageName(part.ImageUrl));

        foreach (var source in sources)
            if (FindInText(packages, source) is { } package) return package;
        return null;
    }

    /// <summary>
    /// Sucht eine Bauform in freiem Text, z.B. einem KiCad-Footprint ("Resistor_SMD:R_0805_2012Metric" → 0805,
    /// "Package_SO:SOIC-8_3.9x4.9mm_P1.27mm" → SOIC-8) oder einer JLCPCB-Angabe ("SOT-23-3" → SOT-23).
    /// </summary>
    public static Package? FindInText(IReadOnlyCollection<Package> packages, string? source)
    {
        if (string.IsNullOrWhiteSpace(source)) return null;
        // Bibliotheksnamen ("Resistor_SMD:") abschneiden, Unterstriche als Trenner lesen.
        var colon = source.IndexOf(':');
        if (colon > 0 && !source[..colon].Contains(' ')) source = source[(colon + 1)..];
        var text = Normalize(source.Replace('_', ' '));

        // Längere Namen zuerst, damit "SOT-23-6" vor "SOT-23" gewinnt.
        foreach (var package in packages.OrderByDescending(p => p.Name.Length))
        {
            var pattern = $@"(?<![A-Z0-9]){Regex.Escape(package.Name.ToUpperInvariant())}(?![A-Z0-9])";
            if (Regex.IsMatch(text, pattern)) return package;
        }
        return null;
    }

    /// <summary>"…/ITP_TI_PDIP-16_N_t.jpg" → "ITP TI PDIP-16 N t" (Unterstriche als Trenner).</summary>
    private static string ImageName(string? url)
    {
        if (string.IsNullOrWhiteSpace(url)) return "";
        var name = Path.GetFileNameWithoutExtension(url.Split('?')[0]);
        return name.Replace('_', ' ');
    }

    private static string Normalize(string text)
    {
        foreach (var (pattern, replacement) in Aliases)
            text = pattern.Replace(text, replacement);
        return text.ToUpperInvariant();
    }
}
