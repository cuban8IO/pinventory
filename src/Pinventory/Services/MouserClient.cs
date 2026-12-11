using System.Collections.Concurrent;
using System.Globalization;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.Options;

namespace Pinventory.Services;

/// <summary>Einstellungen für die Mouser Search API. Der Schlüssel liegt in den User-Secrets ("Mouser:ApiKey").</summary>
public class MouserOptions
{
    public string? ApiKey { get; set; }
}

public record MouserPriceBreak(int Quantity, decimal Price, string? Currency, string Display);

/// <summary>Ein Treffer aus der Mouser-Suche mit allen Angaben, die Pinventory übernimmt.</summary>
public record MouserPart(
    string MouserPartNumber,
    string ManufacturerPartNumber,
    string Manufacturer,
    string Description,
    string? Category,
    string? DataSheetUrl,
    string? ProductUrl,
    string? ImageUrl,
    string? Availability,
    string? LifecycleStatus,
    string? Price,
    IReadOnlyList<KeyValuePair<string, string>> Attributes)
{
    public IReadOnlyList<MouserPriceBreak> PriceBreaks { get; init; } = [];
    public int? InStock { get; init; }
    public string? LeadTime { get; init; }
    public int? MinOrderQuantity { get; init; }
    public int? OrderMultiple { get; init; }
    public string? RohsStatus { get; init; }
    public string? SuggestedReplacement { get; init; }
    public decimal? UnitWeightKg { get; init; }
    public string? OnOrder { get; init; }
    public string? CountryOfOrigin { get; init; }
    public string? Compliance { get; init; }

    public string? Packaging => Attributes.FirstOrDefault(a => a.Key == "Packaging").Value;
    public int? StandardPackQuantity => int.TryParse(Attributes.FirstOrDefault(a => a.Key == "Standard Pack Qty").Value, out var n) ? n : null;
}

public record MouserSearchResult(IReadOnlyList<MouserPart> Parts, int Total, string? Error)
{
    public static MouserSearchResult Fail(string error) => new([], 0, error);
}

/// <summary>
/// Schlanker Client für die Mouser Search API (Stichwort- und Bestellnummernsuche).
/// Ergebnisse werden einen Tag lang zwischengespeichert; Abfragen werden auf 30 pro Minute gedrosselt (Mouser-Limit).
/// </summary>
public class MouserClient(HttpClient http, IOptionsMonitor<MouserOptions> options, ILogger<MouserClient> logger)
{
    private static readonly ConcurrentDictionary<string, (DateTime Time, MouserSearchResult Result)> Cache = new();
    private static readonly TimeSpan CacheDuration = TimeSpan.FromDays(1);
    /// <summary>Höchstzahl der zwischengespeicherten Antworten – darüber fliegen die ältesten raus.</summary>
    private const int CacheLimit = 500;
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    // Drosselung: höchstens 30 Abfragen je 60 Sekunden – gilt für alle Instanzen gemeinsam.
    private const int RequestsPerMinute = 30;
    private static readonly SemaphoreSlim Gate = new(1, 1);
    private static readonly Queue<DateTime> RecentRequests = new();

    public bool IsConfigured => !string.IsNullOrWhiteSpace(options.CurrentValue.ApiKey);

    /// <summary>Stichwortsuche, z.B. "74hc165".</summary>
    public Task<MouserSearchResult> SearchAsync(string keyword, int records = 25, CancellationToken ct = default)
    {
        keyword = keyword.Trim();
        if (keyword.Length < 2) return Task.FromResult(MouserSearchResult.Fail(L("Bitte mindestens 2 Zeichen eingeben.")));
        var body = new
        {
            SearchByKeywordRequest = new
            {
                keyword,
                records,
                startingRecord = 0,
                searchOptions = "None",
                searchWithYourSignUpLanguage = "true",
            },
        };
        return QueryAsync("search/keyword", $"K|{keyword.ToUpperInvariant()}|{records}", body, keyword, ct);
    }

    /// <summary>Genaue Abfrage über die Mouser-Bestellnummer (z.B. "595-SN74HC165N") – für Aktualisierungen.</summary>
    public async Task<MouserPart?> GetByPartNumberAsync(string mouserPartNumber, bool bypassCache = false, CancellationToken ct = default)
    {
        var number = mouserPartNumber.Trim();
        if (number.Length < 2) return null;
        var body = new { SearchByPartRequest = new { mouserPartNumber = number, partSearchOptions = "Exact" } };
        var key = $"P|{number.ToUpperInvariant()}";
        if (bypassCache) Cache.TryRemove(key, out _);
        var result = await QueryAsync("search/partnumber", key, body, number, ct);
        // Nur ein Treffer mit genau dieser Nummer (Groß-/Kleinschreibung, Bindestriche und Leerzeichen egal). Mouser liefert
        // bei unbekannter Nummer teils andere Teile – deren Daten würden sonst bei der Aktualisierung übernommen.
        var wanted = Normalize(number);
        return result.Parts.FirstOrDefault(p => Normalize(p.MouserPartNumber) == wanted);
    }

    private static string Normalize(string number) =>
        new(number.Where(char.IsLetterOrDigit).Select(char.ToUpperInvariant).ToArray());

    /// <summary>Prüft einen (noch nicht gespeicherten) Schlüssel mit einer kleinen Suche. Null = in Ordnung, sonst Fehlermeldung.</summary>
    public async Task<string?> TestKeyAsync(string? apiKey = null, CancellationToken ct = default)
    {
        apiKey = string.IsNullOrWhiteSpace(apiKey) ? null : apiKey.Trim();
        var body = new { SearchByKeywordRequest = new { keyword = "NE555", records = 1, startingRecord = 0, searchOptions = "None", searchWithYourSignUpLanguage = "true" } };
        var result = await QueryAsync("search/keyword", null, body, "Schlüsseltest", ct, apiKey);
        return result.Error;
    }

    private async Task<MouserSearchResult> QueryAsync(string path, string? cacheKey, object body, string label, CancellationToken ct,
        string? apiKey = null)
    {
        apiKey ??= options.CurrentValue.ApiKey;
        if (string.IsNullOrWhiteSpace(apiKey)) return MouserSearchResult.Fail(L("Kein Mouser-API-Schlüssel hinterlegt (Einstellungen → Mouser)."));
        if (cacheKey is not null && Cache.TryGetValue(cacheKey, out var cached) && DateTime.UtcNow - cached.Time < CacheDuration)
            return cached.Result;

        try
        {
            await ThrottleAsync(ct);
            // Achtung: Der Schlüssel steht in der URL – HttpClient-Logging ist in appsettings.json deshalb auf Warning gestellt.
            var url = $"{path}?apiKey={Uri.EscapeDataString(apiKey)}";
            using var response = await http.PostAsJsonAsync(url, body, ct);
            var raw = await response.Content.ReadAsStringAsync(ct);
            logger.LogDebug("Mouser-Antwort für \"{Keyword}\" ({Status}): {Raw}", label, (int)response.StatusCode,
                raw.Length > 4000 ? raw[..4000] + " …" : raw);

            if (!response.IsSuccessStatusCode)
                return MouserSearchResult.Fail(L("Mouser antwortet mit Fehler {0}.", (int)response.StatusCode));

            var dto = JsonSerializer.Deserialize<ResponseDto>(raw, Json);
            var error = dto?.Errors?.FirstOrDefault(e => !string.IsNullOrWhiteSpace(e.Message))?.Message;
            if (error is not null) return MouserSearchResult.Fail($"Mouser: {error}");

            var parts = (dto?.SearchResults?.Parts ?? [])
                .Where(p => !string.IsNullOrWhiteSpace(p.ManufacturerPartNumber) && p.ManufacturerPartNumber != "N/A")
                .Select(ToPart)
                .ToList();
            var result = new MouserSearchResult(parts, dto?.SearchResults?.NumberOfResult ?? parts.Count, null);
            if (cacheKey is not null)
            {
                Cache[cacheKey] = (DateTime.UtcNow, result);
                PruneCache();
            }
            return result;
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException)
        {
            logger.LogWarning("Mouser-Abfrage fehlgeschlagen: {Message}", ex.Message);
            return MouserSearchResult.Fail(L("Mouser ist gerade nicht erreichbar."));
        }
    }

    /// <summary>
    /// Entfernt abgelaufene Einträge und hält den Cache unter <see cref="CacheLimit"/> – bisher wurden abgelaufene
    /// Antworten nur beim Lesen ignoriert, aber nie gelöscht, der Speicher wuchs also mit jeder neuen Suche.
    /// </summary>
    private static void PruneCache()
    {
        var now = DateTime.UtcNow;
        foreach (var (key, entry) in Cache)
            if (now - entry.Time >= CacheDuration) Cache.TryRemove(key, out _);
        var excess = Cache.Count - CacheLimit;
        if (excess <= 0) return;
        foreach (var key in Cache.OrderBy(e => e.Value.Time).Take(excess).Select(e => e.Key).ToList())
            Cache.TryRemove(key, out _);
    }

    /// <summary>Wartet, bis eine weitere Abfrage ins Minutenlimit passt.</summary>
    private static async Task ThrottleAsync(CancellationToken ct)
    {
        await Gate.WaitAsync(ct);
        try
        {
            while (true)
            {
                var now = DateTime.UtcNow;
                while (RecentRequests.Count > 0 && now - RecentRequests.Peek() > TimeSpan.FromSeconds(60)) RecentRequests.Dequeue();
                if (RecentRequests.Count < RequestsPerMinute)
                {
                    RecentRequests.Enqueue(now);
                    return;
                }
                var wait = TimeSpan.FromSeconds(60) - (now - RecentRequests.Peek()) + TimeSpan.FromMilliseconds(200);
                await Task.Delay(wait, ct);
            }
        }
        finally
        {
            Gate.Release();
        }
    }

    /// <summary>
    /// Anzeige der Mouser-Bestellungen ("1000@2027-01-15; 500") in der Sprache des Nutzers: "1.000 am 15.01.2027; 500".
    /// Texte aus früheren Versionen (schon formatiert) bleiben unverändert.
    /// </summary>
    public static string? DisplayOnOrder(string? stored)
    {
        if (string.IsNullOrWhiteSpace(stored)) return null;
        var parts = new List<string>();
        foreach (var item in stored.Split(';', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
        {
            var pieces = item.Split('@');
            if (!int.TryParse(pieces[0], NumberStyles.None, CultureInfo.InvariantCulture, out var quantity)) return stored;
            if (pieces.Length == 1) parts.Add(quantity.ToString("N0", CultureInfo.CurrentCulture));
            else if (pieces.Length == 2 && DateTime.TryParseExact(pieces[1], "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date))
                parts.Add(L("{0:N0} am {1:d}", quantity, date));
            else return stored;
        }
        return string.Join("; ", parts);
    }

    private static int? Int(string? s) =>
        int.TryParse((s ?? "").Replace(".", "").Replace(",", "").Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var n) ? n : null;

    private static string? Text(string? s) => string.IsNullOrWhiteSpace(s) ? null : s.Trim();

    private static MouserPart ToPart(PartDto p)
    {
        var breaks = (p.PriceBreaks ?? [])
            .Where(b => b.Quantity > 0 && b.RawPrice is > 0)
            .OrderBy(b => b.Quantity)
            .Select(b => new MouserPriceBreak(b.Quantity, b.RawPrice!.Value, b.Currency,
                b.Price ?? $"{b.RawPrice.Value.ToString("0.000", CultureInfo.InvariantCulture)} {b.Currency}".Trim()))
            .ToList();

        // Das Ergebnis landet im gemeinsamen Cache und in der Datenbank – also ohne Sprache der aktuellen Anfrage speichern.
        var onOrder = (p.AvailabilityOnOrder ?? [])
            .Where(o => o.Quantity > 0)
            .Select(o => o.Date is DateTime d
                ? $"{o.Quantity.ToString(CultureInfo.InvariantCulture)}@{d.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)}"
                : o.Quantity.ToString(CultureInfo.InvariantCulture))
            .ToList();

        var compliance = (p.ProductCompliance ?? [])
            .Where(c => c.ComplianceName is "TARIC" or "ECCN" or "USHTS" && !string.IsNullOrWhiteSpace(c.ComplianceValue))
            .Select(c => $"{c.ComplianceName} {c.ComplianceValue}")
            .ToList();

        return new MouserPart(
            MouserPartNumber: p.MouserPartNumber ?? "",
            ManufacturerPartNumber: p.ManufacturerPartNumber!.Trim(),
            Manufacturer: p.Manufacturer?.Trim() ?? "",
            Description: p.Description?.Trim() ?? "",
            Category: Text(p.Category),
            DataSheetUrl: Text(p.DataSheetUrl),
            ProductUrl: Text(p.ProductDetailUrl),
            ImageUrl: Text(p.ImagePath),
            Availability: Text(p.Availability),
            LifecycleStatus: Text(p.LifecycleStatus),
            Price: breaks.FirstOrDefault()?.Display,
            Attributes: (p.ProductAttributes ?? [])
                .Where(a => !string.IsNullOrWhiteSpace(a.AttributeName) && !string.IsNullOrWhiteSpace(a.AttributeValue))
                .Select(a => new KeyValuePair<string, string>(a.AttributeName!, a.AttributeValue!))
                .ToList())
        {
            PriceBreaks = breaks,
            InStock = Int(p.AvailabilityInStock) ?? (p.Availability is { } a && a.Contains("In Stock", StringComparison.OrdinalIgnoreCase) ? Int(a.Split(' ')[0]) : null),
            LeadTime = Text(p.LeadTime),
            MinOrderQuantity = Int(p.Min),
            OrderMultiple = Int(p.Mult),
            RohsStatus = Text(p.ROHSStatus),
            SuggestedReplacement = Text(p.SuggestedReplacement),
            UnitWeightKg = p.UnitWeightKg?.UnitWeight is double w and > 0 ? (decimal)w : null,
            OnOrder = onOrder.Count == 0 ? null : string.Join("; ", onOrder),
            CountryOfOrigin = Text(p.TradeCompliance?.FirstOrDefault(c => c.ComplianceName == "Country of Origin")?.ComplianceValue),
            Compliance = compliance.Count == 0 ? null : string.Join(" · ", compliance),
        };
    }

    // ---- Antwortformat der Mouser API (nur benötigte Felder) ----

    private sealed class ResponseDto
    {
        public List<ErrorDto>? Errors { get; set; }
        public ResultsDto? SearchResults { get; set; }
    }

    private sealed class ErrorDto
    {
        public string? Message { get; set; }
    }

    private sealed class ResultsDto
    {
        public int NumberOfResult { get; set; }
        public List<PartDto>? Parts { get; set; }
    }

    private sealed class PartDto
    {
        public string? MouserPartNumber { get; set; }
        public string? ManufacturerPartNumber { get; set; }
        public string? Manufacturer { get; set; }
        public string? Description { get; set; }
        public string? Category { get; set; }
        public string? DataSheetUrl { get; set; }
        public string? ProductDetailUrl { get; set; }
        public string? ImagePath { get; set; }
        public string? Availability { get; set; }
        public string? AvailabilityInStock { get; set; }
        public List<OnOrderDto>? AvailabilityOnOrder { get; set; }
        public string? LeadTime { get; set; }
        public string? LifecycleStatus { get; set; }
        public string? Min { get; set; }
        public string? Mult { get; set; }
        public string? ROHSStatus { get; set; }
        public string? SuggestedReplacement { get; set; }
        public WeightDto? UnitWeightKg { get; set; }
        public List<AttributeDto>? ProductAttributes { get; set; }
        public List<PriceDto>? PriceBreaks { get; set; }
        public List<ComplianceDto>? ProductCompliance { get; set; }
        public List<ComplianceDto>? TradeCompliance { get; set; }
    }

    private sealed class AttributeDto
    {
        public string? AttributeName { get; set; }
        public string? AttributeValue { get; set; }
    }

    private sealed class PriceDto
    {
        public int Quantity { get; set; }
        public string? Price { get; set; }
        public decimal? RawPrice { get; set; }
        public string? Currency { get; set; }
    }

    private sealed class OnOrderDto
    {
        public int Quantity { get; set; }
        public DateTime? Date { get; set; }
    }

    private sealed class WeightDto
    {
        public double? UnitWeight { get; set; }
    }

    private sealed class ComplianceDto
    {
        public string? ComplianceName { get; set; }
        public string? ComplianceValue { get; set; }
    }
}
