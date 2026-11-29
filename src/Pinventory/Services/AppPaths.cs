namespace Pinventory.Services;

/// <summary>
/// Ablageorte von Pinventory: Datenbank, heruntergeladene Dateien, Einstellungen und Zertifikate.
/// Einstellbar über <c>Pinventory:DataDirectory</c> (Umgebungsvariable <c>Pinventory__DataDirectory</c>), Standard ist das
/// Projektverzeichnis – eine Entwickler-Kopie nutzt also weiter <c>src/Pinventory/pinventory.db</c>.
/// </summary>
public sealed class AppPaths
{
    public AppPaths(string dataDirectory)
    {
        DataDirectory = Path.GetFullPath(dataDirectory);
        Directory.CreateDirectory(DataDirectory);
    }

    public static AppPaths FromConfiguration(IConfiguration config, string contentRoot)
    {
        var configured = config["Pinventory:DataDirectory"];
        return new AppPaths(string.IsNullOrWhiteSpace(configured) ? contentRoot : Path.Combine(contentRoot, configured));
    }

    public string DataDirectory { get; }
    public string DatabaseFile => Path.Combine(DataDirectory, "pinventory.db");
    public string FilesDirectory => Path.Combine(DataDirectory, "files");
    public string CertificatesDirectory => Path.Combine(DataDirectory, "certs");

    /// <summary>In der App geänderte Einstellungen (Mouser-Schlüssel, HTTPS …) – überschreibt appsettings.json und Umgebungsvariablen.</summary>
    public string SettingsFile => Path.Combine(DataDirectory, "pinventory.settings.json");

    public string DefaultConnectionString => $"Data Source={DatabaseFile}";
}
