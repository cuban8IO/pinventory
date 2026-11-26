using System.Collections.Concurrent;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.Options;

namespace Pinventory.Services;

/// <summary>Einstellungen für die Mouser Search API. Der Schlüssel liegt in den User-Secrets ("Mouser:ApiKey").</summary>
public class MouserOptions
{
    public string? ApiKey { get; set; }
}

/// <summary>Ein Treffer aus der Mouser-Suche, bereits auf das Nötige reduziert.</summary>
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
    IReadOnlyList<KeyValuePair<string, string>> Attributes);

public record MouserSearchResult(IReadOnlyList<MouserPart> Parts, int Total, string? Error)
{
    public static MouserSearchResult Fail(string error) => new([], 0, error);
}

/// <summary>
/// Schlanker Client für die Mouser Search API (Suche per Stichwort).
/// Ergebnisse werden einen Tag lang zwischengespeichert, um das Tageslimit (1.000 Abfragen) zu schonen.
/// </summary>
public class MouserClient(HttpClient http, IOptions<MouserOptions> options, ILogger<MouserClient> logger)
{
    private static readonly ConcurrentDictionary<string, (DateTime Time, MouserSearchResult Result)> Cache = new();
    private static readonly TimeSpan CacheDuration = TimeSpan.FromDays(1);
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public bool IsConfigured => !string.IsNullOrWhiteSpace(options.Value.ApiKey);

    public async Task<MouserSearchResult> SearchAsync(string keyword, int records = 25, CancellationToken ct = default)
    {
        keyword = keyword.Trim();
        if (keyword.Length < 2) return MouserSearchResult.Fail("Bitte mindestens 2 Zeichen eingeben.");
        if (!IsConfigured) return MouserSearchResult.Fail("Kein Mouser-API-Schlüssel hinterlegt (siehe README).");

        var cacheKey = $"{keyword.ToUpperInvariant()}|{records}";
        if (Cache.TryGetValue(cacheKey, out var cached) && DateTime.UtcNow - cached.Time < CacheDuration)
            return cached.Result;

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

        try
        {
            // Achtung: Der Schlüssel steht in der URL – HttpClient-Logging ist in appsettings.json deshalb auf Warning gestellt.
            var url = $"search/keyword?apiKey={Uri.EscapeDataString(options.Value.ApiKey!)}";
            using var response = await http.PostAsJsonAsync(url, body, ct);
            var raw = await response.Content.ReadAsStringAsync(ct);
            logger.LogDebug("Mouser-Antwort für \"{Keyword}\" ({Status}): {Raw}", keyword, (int)response.StatusCode,
                raw.Length > 4000 ? raw[..4000] + " …" : raw);

            if (!response.IsSuccessStatusCode)
                return MouserSearchResult.Fail($"Mouser antwortet mit Fehler {(int)response.StatusCode}.");

            var dto = JsonSerializer.Deserialize<ResponseDto>(raw, Json);
            var error = dto?.Errors?.FirstOrDefault(e => !string.IsNullOrWhiteSpace(e.Message))?.Message;
            if (error is not null) return MouserSearchResult.Fail($"Mouser: {error}");

            var parts = (dto?.SearchResults?.Parts ?? [])
                .Where(p => !string.IsNullOrWhiteSpace(p.ManufacturerPartNumber) && p.ManufacturerPartNumber != "N/A")
                .Select(ToPart)
                .ToList();
            var result = new MouserSearchResult(parts, dto?.SearchResults?.NumberOfResult ?? parts.Count, null);
            Cache[cacheKey] = (DateTime.UtcNow, result);
            return result;
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException)
        {
            logger.LogWarning("Mouser-Suche fehlgeschlagen: {Message}", ex.Message);
            return MouserSearchResult.Fail("Mouser ist gerade nicht erreichbar.");
        }
    }

    private static MouserPart ToPart(PartDto p) => new(
        MouserPartNumber: p.MouserPartNumber ?? "",
        ManufacturerPartNumber: p.ManufacturerPartNumber!.Trim(),
        Manufacturer: p.Manufacturer?.Trim() ?? "",
        Description: p.Description?.Trim() ?? "",
        Category: p.Category,
        DataSheetUrl: string.IsNullOrWhiteSpace(p.DataSheetUrl) ? null : p.DataSheetUrl,
        ProductUrl: p.ProductDetailUrl,
        ImageUrl: p.ImagePath,
        Availability: p.Availability,
        LifecycleStatus: p.LifecycleStatus,
        Price: p.PriceBreaks?.OrderBy(b => b.Quantity).FirstOrDefault()?.Price,
        Attributes: (p.ProductAttributes ?? [])
            .Where(a => !string.IsNullOrWhiteSpace(a.AttributeName) && !string.IsNullOrWhiteSpace(a.AttributeValue))
            .Select(a => new KeyValuePair<string, string>(a.AttributeName!, a.AttributeValue!))
            .ToList());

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
        public string? LifecycleStatus { get; set; }
        public List<AttributeDto>? ProductAttributes { get; set; }
        public List<PriceDto>? PriceBreaks { get; set; }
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
    }
}
