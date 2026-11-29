using System.Text.Json;
using System.Text.Json.Nodes;

namespace Pinventory.Services;

/// <summary>
/// Schreibt Einstellungen aus der App in <see cref="AppPaths.SettingsFile"/>. Die Datei ist als letzte Konfigurationsquelle
/// eingebunden; nach dem Speichern wird die Konfiguration neu geladen, die Werte gelten also sofort
/// (Ausnahme: HTTPS-Endpunkte – die brauchen einen Neustart).
/// </summary>
public sealed class UserSettings(AppPaths paths, IConfiguration config, ILogger<UserSettings> logger)
{
    private static readonly JsonSerializerOptions Json = new() { WriteIndented = true, TypeInfoResolver = new System.Text.Json.Serialization.Metadata.DefaultJsonTypeInfoResolver() };
    private static readonly Lock Sync = new();

    public const string MouserApiKey = "Mouser:ApiKey";
    public const string PublicBaseUrl = "Pinventory:PublicBaseUrl";
    public const string NightlyRefresh = "Pinventory:MouserNightlyRefresh";
    public const string NightlyLimit = "Pinventory:MouserNightlyLimit";
    public const string NightlyHour = "Pinventory:MouserNightlyHour";
    public const string UpdateCheck = "Pinventory:UpdateCheck";
    public const string HttpsEnabled = "Pinventory:Https:Enabled";
    public const string HttpsPort = "Pinventory:Https:Port";
    public const string HttpsCertificate = "Pinventory:Https:Certificate";
    public const string HttpsPassword = "Pinventory:Https:Password";

    public const int DefaultHttpsPort = 5286;

    public string? Get(string key) => config[key];
    public T Get<T>(string key, T fallback) => config.GetValue(key, fallback)!;

    /// <summary>Ist der Wert in der Einstellungsdatei gesetzt (und nicht nur in appsettings.json, User-Secrets oder Umgebung)?</summary>
    public bool IsStoredInFile(string key) => Find(Load(), key) is not null;

    /// <summary>Setzt mehrere Werte auf einmal. <c>null</c> entfernt den Eintrag.</summary>
    public void Set(IReadOnlyDictionary<string, object?> values)
    {
        lock (Sync)
        {
            var root = Load();
            foreach (var (key, value) in values)
            {
                var segments = key.Split(':');
                var node = root;
                foreach (var segment in segments[..^1])
                {
                    if (node[segment] is not JsonObject child)
                        node[segment] = child = new JsonObject();
                    node = child;
                }
                if (value is null) node.Remove(segments[^1]);
                else node[segments[^1]] = ToNode(value);
            }
            var temp = paths.SettingsFile + ".tmp";
            File.WriteAllText(temp, root.ToJsonString(Json));
            File.Move(temp, paths.SettingsFile, overwrite: true);
        }
        if (config is IConfigurationRoot rootConfig) rootConfig.Reload();
        logger.LogInformation("Einstellungen gespeichert: {Keys}", string.Join(", ", values.Keys));
    }

    public void Set(string key, object? value) => Set(new Dictionary<string, object?> { [key] = value });

    private static JsonNode ToNode(object value) => value switch
    {
        bool b => JsonValue.Create(b),
        int i => JsonValue.Create(i),
        long l => JsonValue.Create(l),
        double d => JsonValue.Create(d),
        _ => JsonValue.Create(Convert.ToString(value, System.Globalization.CultureInfo.InvariantCulture))!,
    };

    private JsonObject Load()
    {
        try
        {
            if (File.Exists(paths.SettingsFile) && JsonNode.Parse(File.ReadAllText(paths.SettingsFile)) is JsonObject o) return o;
        }
        catch (JsonException ex)
        {
            logger.LogWarning("Einstellungsdatei ist beschädigt und wird neu angelegt: {Message}", ex.Message);
        }
        return new JsonObject();
    }

    private static JsonNode? Find(JsonObject root, string key)
    {
        JsonNode? node = root;
        foreach (var segment in key.Split(':'))
            node = node is JsonObject o && o.TryGetPropertyValue(segment, out var child) ? child : null;
        return node;
    }
}
