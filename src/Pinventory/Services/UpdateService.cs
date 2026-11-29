using System.Net.Http.Headers;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Pinventory.Services;

public record ReleaseInfo(string Tag, string Version, string Name, string Url, DateTimeOffset? PublishedAt, bool Prerelease, string Notes);

public record UpdateStatus(ReleaseInfo? Latest, ReleaseInfo? Dev, bool UpdateAvailable, string? Error, DateTimeOffset CheckedAt);

/// <summary>
/// Fragt die GitHub-Releases ab: neueste stabile Version und der laufende Dev-Build (Release-Tag "dev").
/// Ergebnis wird 6 Stunden zwischengespeichert; abschaltbar über <c>Pinventory:UpdateCheck</c>.
/// </summary>
public sealed class UpdateService(IHttpClientFactory httpFactory, ILogger<UpdateService> logger)
{
    private static readonly TimeSpan CacheDuration = TimeSpan.FromHours(6);
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    private readonly SemaphoreSlim gate = new(1, 1);
    private UpdateStatus? cached;

    public async Task<UpdateStatus> CheckAsync(bool force = false, CancellationToken ct = default)
    {
        await gate.WaitAsync(ct);
        try
        {
            if (!force && cached is not null && DateTimeOffset.UtcNow - cached.CheckedAt < CacheDuration) return cached;
            cached = await QueryAsync(ct);
            return cached;
        }
        finally
        {
            gate.Release();
        }
    }

    private async Task<UpdateStatus> QueryAsync(CancellationToken ct)
    {
        try
        {
            var http = httpFactory.CreateClient("github");
            var releases = await http.GetFromJsonAsync<List<ReleaseDto>>($"repos/{AppInfo.Repository}/releases?per_page=20", Json, ct) ?? [];
            var visible = releases.Where(r => !r.Draft).Select(ToInfo).ToList();
            var latest = visible.Where(r => !r.Prerelease).OrderByDescending(r => ParseVersion(r.Version)).FirstOrDefault();
            var dev = visible.FirstOrDefault(r => r.Tag.Equals("dev", StringComparison.OrdinalIgnoreCase));
            var available = latest is not null && ParseVersion(latest.Version) > ParseVersion(AppInfo.Version);
            return new UpdateStatus(latest, dev, available, null, DateTimeOffset.UtcNow);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException or NotSupportedException)
        {
            logger.LogInformation("Update-Prüfung fehlgeschlagen: {Message}", ex.Message);
            return new UpdateStatus(null, null, false, ex.Message, DateTimeOffset.UtcNow);
        }
    }

    private static ReleaseInfo ToInfo(ReleaseDto r) => new(
        r.TagName ?? "",
        (r.TagName ?? "").TrimStart('v', 'V'),
        string.IsNullOrWhiteSpace(r.Name) ? r.TagName ?? "" : r.Name,
        r.HtmlUrl ?? AppInfo.RepositoryUrl + "/releases",
        r.PublishedAt,
        r.Prerelease,
        r.Body ?? "");

    /// <summary>Vergleichbare Version: "1.2.3" &gt; "1.2.3-dev.5" &gt; "1.2.2". Unbekanntes Format zählt als 0.0.</summary>
    public static AppVersion ParseVersion(string? text) => AppVersion.Parse(text);

    private sealed class ReleaseDto
    {
        [JsonPropertyName("tag_name")] public string? TagName { get; set; }
        public string? Name { get; set; }
        [JsonPropertyName("html_url")] public string? HtmlUrl { get; set; }
        [JsonPropertyName("published_at")] public DateTimeOffset? PublishedAt { get; set; }
        public bool Prerelease { get; set; }
        public bool Draft { get; set; }
        public string? Body { get; set; }
    }

    public static void ConfigureClient(HttpClient client)
    {
        client.BaseAddress = new Uri("https://api.github.com/");
        client.Timeout = TimeSpan.FromSeconds(10);
        client.DefaultRequestHeaders.UserAgent.Add(new ProductInfoHeaderValue("Pinventory", AppInfo.Version.Split('-')[0]));
        client.DefaultRequestHeaders.Accept.ParseAdd("application/vnd.github+json");
    }
}

/// <summary>Version für den Vergleich: Kernversion, dann stabil vor Vorabversion, dann Build-Nummer der Vorabversion.</summary>
public readonly record struct AppVersion(Version Core, bool Stable, int Build) : IComparable<AppVersion>
{
    public static AppVersion Parse(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return new(new Version(0, 0), false, 0);
        var plain = text.Split('+')[0].Trim().TrimStart('v', 'V');
        var dash = plain.IndexOf('-');
        var core = dash >= 0 ? plain[..dash] : plain;
        var suffix = dash >= 0 ? plain[(dash + 1)..] : "";
        if (!Version.TryParse(core.Contains('.') ? core : core + ".0", out var version)) version = new Version(0, 0);
        var build = int.TryParse(suffix.Split('.').LastOrDefault(), out var b) ? b : 0;
        return new(version, suffix.Length == 0, build);
    }

    public int CompareTo(AppVersion other)
    {
        var c = Core.CompareTo(other.Core);
        if (c != 0) return c;
        c = Stable.CompareTo(other.Stable);
        return c != 0 ? c : Build.CompareTo(other.Build);
    }

    public static bool operator >(AppVersion a, AppVersion b) => a.CompareTo(b) > 0;
    public static bool operator <(AppVersion a, AppVersion b) => a.CompareTo(b) < 0;
}
