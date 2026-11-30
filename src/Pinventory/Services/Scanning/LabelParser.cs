using System.Text.RegularExpressions;

namespace Pinventory.Services.Scanning;

public enum LabelSource { Unknown, Mouser, DigiKey, Lcsc, Ecia, Location, Text }

/// <summary>Was aus einem gescannten Code herausgelesen wurde.</summary>
public sealed record ScannedLabel(LabelSource Source, string Raw)
{
    /// <summary>Hersteller-Teilenummer (MPN).</summary>
    public string? PartNumber { get; init; }
    public string? Manufacturer { get; init; }
    public string? MouserPartNumber { get; init; }
    public string? DigiKeyPartNumber { get; init; }
    public string? LcscPartNumber { get; init; }
    public int? Quantity { get; init; }
    public string? PurchaseOrder { get; init; }
    public string? CountryOfOrigin { get; init; }
    public string? LotCode { get; init; }
    public string? DateCode { get; init; }

    /// <summary>Lagernummer aus einem Pinventory-QR-Etikett ("…/l/1-02-03").</summary>
    public string? LocationCode { get; init; }

    /// <summary>Suchbegriff für Lager bzw. Mouser: Mouser-Nr., sonst MPN, sonst der gescannte Text.</summary>
    public string? SearchTerm => MouserPartNumber ?? PartNumber ?? (Source == LabelSource.Text ? Raw.Trim() : null);
}

/// <summary>
/// Liest Etiketten von Bauteiltüten:
/// <list type="bullet">
/// <item>Mouser und DigiKey: DataMatrix im Format ECIA / ANSI MH10.8.2 (ISO/IEC 15434): <c>[)&gt;␞06␝1P…␝Q…␝…</c></item>
/// <item>LCSC: QR-Code wie <c>{pbn:…,on:…,pc:C25804,pm:0603WAF1002T5E,qty:100,…}</c></item>
/// <item>Pinventory-Box-Etiketten (QR-Code mit Adresse <c>…/l/1-02-03</c>)</item>
/// <item>sonst: einfacher Text (z.B. 1D-Barcode mit Teilenummer)</item>
/// </list>
/// </summary>
public static partial class LabelParser
{
    private const char RecordSeparator = '\u001E';
    private const char GroupSeparator = '\u001D';
    private const char EndOfTransmission = '\u0004';

    // Ersatzdarstellungen der Steuerzeichen, wie sie Handscanner bzw. Eingabefelder liefern.
    private static readonly string[] GroupSeparatorStandIns = ["␝", "{GS}", "<GS>", "^]", "\\x1D", "\\u001d"];
    private static readonly string[] RecordSeparatorStandIns = ["␞", "{RS}", "<RS>", "^^", "\\x1E", "\\u001e"];

    [GeneratedRegex(@"^(\d{0,3}[A-Z])(.*)$")]
    private static partial Regex DataIdentifier();

    [GeneratedRegex(@"/l/([0-9]+(?:[-.][0-9]+)*)/?(?:[?#].*)?$", RegexOptions.IgnoreCase)]
    private static partial Regex LocationUrl();

    [GeneratedRegex(@"\{?\s*(\w+)\s*:\s*([^,}]*)")]
    private static partial Regex LcscPair();

    public static ScannedLabel Parse(string? raw)
    {
        var text = (raw ?? "").Trim('\r', '\n', ' ', '\t', EndOfTransmission);
        if (text.Length == 0) return new ScannedLabel(LabelSource.Unknown, "");

        if (LocationUrl().Match(text) is { Success: true } location)
            return new ScannedLabel(LabelSource.Location, text) { LocationCode = location.Groups[1].Value.Replace('.', '-') };

        if (text.StartsWith('{') && text.Contains("pm:", StringComparison.OrdinalIgnoreCase))
            return ParseLcsc(text);

        var normalized = Normalize(text);
        if (normalized.Contains("[)>", StringComparison.Ordinal) && normalized.Contains(GroupSeparator))
            return ParseEcia(normalized, text);

        return new ScannedLabel(LabelSource.Text, text);
    }

    private static string Normalize(string text)
    {
        foreach (var s in GroupSeparatorStandIns) text = text.Replace(s, GroupSeparator.ToString());
        foreach (var s in RecordSeparatorStandIns) text = text.Replace(s, RecordSeparator.ToString());
        return text;
    }

    private static ScannedLabel ParseEcia(string text, string raw)
    {
        string? mpn = null, manufacturer = null, customerPart = null, po = null, country = null, lot = null, date = null;
        int? quantity = null;
        var digiKeyHints = false;

        // Kopf "[)>␞06" überspringen, Felder an GS trennen, RS/EOT am Ende entfernen.
        var start = text.IndexOf("[)>", StringComparison.Ordinal);
        var body = text[(start + 3)..].TrimStart(RecordSeparator);
        foreach (var rawField in body.Split(GroupSeparator))
        {
            var field = rawField.Trim(RecordSeparator, EndOfTransmission, ' ');
            if (field is "06" or "" || DataIdentifier().Match(field) is not { Success: true } m) continue;
            var (id, value) = (m.Groups[1].Value, m.Groups[2].Value.Trim());
            if (value.Length == 0) continue;
            switch (id)
            {
                case "1P": mpn = value; break;
                case "P": customerPart = value; break;
                case "Q": quantity = int.TryParse(value, out var q) ? q : quantity; break;
                case "K": po ??= value; break;
                case "4L": country = value; break;
                case "1T": lot = value; break;
                case "9D" or "10D": date = value; break;
                case "1V" or "V": manufacturer ??= value; break;
                case "1K" or "10K" or "11K" or "11Z" or "12Z" or "13Z" or "20Z": digiKeyHints |= id is "11Z" or "12Z" or "13Z" or "20Z"; break;
            }
        }

        // "P" ist die Teilenummer des Kunden bzw. Händlers: DigiKey-Nummern enden auf "-ND", Mouser-Nummern beginnen mit "123-".
        string? digiKey = null, mouser = null;
        if (customerPart is not null)
        {
            if (customerPart.EndsWith("-ND", StringComparison.OrdinalIgnoreCase)) digiKey = customerPart;
            else if (Regex.IsMatch(customerPart, @"^\d{2,3}-\S+$")) mouser = customerPart;
        }
        var source = digiKey is not null || digiKeyHints ? LabelSource.DigiKey : mouser is not null ? LabelSource.Mouser : LabelSource.Ecia;
        return new ScannedLabel(source, raw)
        {
            PartNumber = mpn,
            Manufacturer = manufacturer,
            MouserPartNumber = mouser,
            DigiKeyPartNumber = digiKey,
            Quantity = quantity,
            PurchaseOrder = po,
            CountryOfOrigin = country,
            LotCode = lot,
            DateCode = date,
        };
    }

    private static ScannedLabel ParseLcsc(string text)
    {
        var values = LcscPair().Matches(text)
            .GroupBy(m => m.Groups[1].Value.ToLowerInvariant())
            .ToDictionary(g => g.Key, g => g.First().Groups[2].Value.Trim());
        string? Get(string key) => values.TryGetValue(key, out var v) && v.Length > 0 && v != "null" ? v : null;
        return new ScannedLabel(LabelSource.Lcsc, text)
        {
            PartNumber = Get("pm"),
            LcscPartNumber = Get("pc"),
            Quantity = int.TryParse(Get("qty"), out var q) ? q : null,
            PurchaseOrder = Get("on"),
        };
    }
}
