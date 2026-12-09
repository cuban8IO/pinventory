using Microsoft.AspNetCore.Components.Forms;
using static Pinventory.Services.Loc;

namespace Pinventory.Services;

/// <summary>
/// Liest hochgeladene Dateien mit Größengrenze. Ist eine Datei zu groß oder bricht das Lesen ab, kommt eine
/// <see cref="UploadException"/> mit verständlicher Meldung – ungefangen würde die Ausnahme sonst die Verbindung
/// zur Seite beenden.
/// </summary>
public static class Uploads
{
    public const long MB = 1024 * 1024;

    public static async Task<MemoryStream> ReadAsync(IBrowserFile file, long maxBytes, CancellationToken ct = default)
    {
        // Vorab prüfen: So wird eine zu große Datei gar nicht erst übertragen.
        if (file.Size > maxBytes)
            throw new UploadException(L("\"{0}\" ist zu groß ({1}) – höchstens {2} sind erlaubt.", file.Name, Format(file.Size), Format(maxBytes)));
        try
        {
            await using var stream = file.OpenReadStream(maxBytes, ct);
            var buffer = new MemoryStream();
            await stream.CopyToAsync(buffer, ct);
            buffer.Position = 0;
            return buffer;
        }
        catch (IOException ex)
        {
            throw new UploadException(L("\"{0}\" konnte nicht gelesen werden. Bitte erneut versuchen.", file.Name), ex);
        }
    }

    public static async Task<byte[]> ReadBytesAsync(IBrowserFile file, long maxBytes, CancellationToken ct = default)
    {
        using var buffer = await ReadAsync(file, maxBytes, ct);
        return buffer.ToArray();
    }

    private static string Format(long bytes) =>
        bytes >= MB ? $"{bytes / (double)MB:0.#} MB" : $"{Math.Max(1, bytes / 1024)} KB";
}

public sealed class UploadException(string message, Exception? inner = null) : Exception(message, inner);
