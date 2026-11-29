namespace Pinventory.Services;

/// <summary>
/// Lokale Ablage für Datenblätter und Produktbilder im Ordner "files" neben der Datenbank.
/// Die Dateien sind unter /files/… im Browser abrufbar.
/// </summary>
public class FileStore(IWebHostEnvironment env, HttpClient http, ILogger<FileStore> logger)
{
    private const long MaxBytes = 25 * 1024 * 1024;

    public string Root { get; } = Path.Combine(env.ContentRootPath, "files");

    /// <summary>Adresse für den Browser, z.B. "files/v12/datenblatt.pdf".</summary>
    public static string Url(string relativePath) => "files/" + relativePath.Replace('\\', '/');

    /// <summary>Lädt eine Datei herunter und legt sie unter v{variantId}/ ab. Null, wenn es nicht klappt.</summary>
    public async Task<string?> DownloadAsync(int variantId, string url, string baseName, bool pdfOnly, CancellationToken ct = default)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) || uri.Scheme is not ("http" or "https")) return null;
        try
        {
            using var response = await http.GetAsync(uri, HttpCompletionOption.ResponseHeadersRead, ct);
            if (!response.IsSuccessStatusCode)
            {
                logger.LogInformation("Download {Url} fehlgeschlagen: {Status}", uri.Host, (int)response.StatusCode);
                return null;
            }
            if (response.Content.Headers.ContentLength > MaxBytes) return null;




            await using var source = await response.Content.ReadAsStreamAsync(ct);
            using var buffer = new MemoryStream();
            await source.CopyToAsync(buffer, ct);
            if (buffer.Length is 0 or > MaxBytes) return null;
            // Am Inhalt prüfen – Bot-Schutzseiten kommen gern als HTML mit Bild-Endung zurück.
            var kind = Sniff(buffer);
            if (pdfOnly ? kind != ".pdf" : kind is null or ".pdf") return null;

            buffer.Position = 0;
            return await SaveAsync(variantId, baseName + kind, buffer, ct);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or IOException)
        {
            logger.LogInformation("Download {Url} fehlgeschlagen: {Message}", uri.Host, ex.Message);
            return null;
        }
    }

    /// <summary>Speichert eine Datei unter v{variantId}/{fileName} und liefert den relativen Pfad.</summary>
    public async Task<string> SaveAsync(int variantId, string fileName, Stream content, CancellationToken ct = default)
    {
        var safeName = string.Concat(Path.GetFileName(fileName).Select(c => Path.GetInvalidFileNameChars().Contains(c) ? '_' : c));
        var relative = Path.Combine($"v{variantId}", safeName);
        var full = Path.Combine(Root, relative);
        Directory.CreateDirectory(Path.GetDirectoryName(full)!);
        await using (var file = File.Create(full))
            await content.CopyToAsync(file, ct);
        return relative.Replace('\\', '/');
    }

    public void Delete(string? relativePath)
    {
        if (string.IsNullOrWhiteSpace(relativePath)) return;
        var full = Path.GetFullPath(Path.Combine(Root, relativePath));
        if (full.StartsWith(Path.GetFullPath(Root), StringComparison.OrdinalIgnoreCase) && File.Exists(full)) File.Delete(full);
    }

    /// <summary>Dateityp anhand der ersten Bytes: ".pdf", ".jpg", ".png", ".gif", ".webp" – sonst null.</summary>
    private static string? Sniff(MemoryStream stream)
    {
        var b = stream.GetBuffer();
        if (stream.Length < 12) return null;
        if (b[0] == '%' && b[1] == 'P' && b[2] == 'D' && b[3] == 'F') return ".pdf";
        if (b[0] == 0xFF && b[1] == 0xD8 && b[2] == 0xFF) return ".jpg";
        if (b[0] == 0x89 && b[1] == 'P' && b[2] == 'N' && b[3] == 'G') return ".png";
        if (b[0] == 'G' && b[1] == 'I' && b[2] == 'F') return ".gif";
        if (b[0] == 'R' && b[1] == 'I' && b[2] == 'F' && b[3] == 'F' && b[8] == 'W' && b[9] == 'E' && b[10] == 'B' && b[11] == 'P') return ".webp";
        return null;
    }
}
