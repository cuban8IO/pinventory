using SkiaSharp;
using ZXing;
using ZXing.Common;
using ZXing.SkiaSharp;
using static Pinventory.Services.Loc;

namespace Pinventory.Services.Scanning;

/// <summary>
/// Liest DataMatrix-, QR- und Code-128-Codes aus einem Foto (z.B. vom Handy). Funktioniert in jedem Browser –
/// auch ohne HTTPS und ohne BarcodeDetector-Unterstützung (iPhone, Firefox).
/// </summary>
public sealed class BarcodeImageDecoder(ILogger<BarcodeImageDecoder> logger)
{
    /// <summary>Längste Kante, mit der ausgewertet wird – reicht für Etiketten, die einen Teil des Bildes füllen.</summary>
    private const int MaxEdge = 2000;

    /// <summary>
    /// Mehr Pixel werden nie dekodiert (40 MP ≈ 160 MB). JPEG-Fotos werden schon beim Dekodieren verkleinert und kommen
    /// gar nicht in die Nähe; die Grenze trifft Formate ohne verkleinertes Dekodieren (PNG) und präparierte Dateien,
    /// die bei wenigen KB Dateigröße Gigabytes an Pixeln anfordern.
    /// </summary>
    private const long MaxDecodedPixels = 40_000_000;

    /// <summary>Höchstens zwei Fotos gleichzeitig – jedes braucht kurz einiges an Speicher und Rechenzeit.</summary>
    private readonly SemaphoreSlim gate = new(2);

    /// <summary>
    /// Liefert die erkannten Codes (2D-Codes zuerst). Wirft <see cref="UploadException"/>, wenn das Bild zu groß ist.
    /// </summary>
    public async Task<List<string>> DecodeAsync(Stream image, CancellationToken ct = default)
    {
        await gate.WaitAsync(ct);
        try
        {
            return await Task.Run(() => Decode(image), ct);
        }
        finally
        {
            gate.Release();
        }
    }

    private List<string> Decode(Stream image)
    {
        try
        {
            using var bitmap = Load(image);
            if (bitmap is null) return [];

            var reader = new BarcodeReader
            {
                AutoRotate = true,
                Options = new DecodingOptions
                {
                    TryHarder = true,
                    TryInverted = true,
                    PossibleFormats = [BarcodeFormat.DATA_MATRIX, BarcodeFormat.QR_CODE, BarcodeFormat.CODE_128, BarcodeFormat.PDF_417],
                },
            };
            var results = reader.DecodeMultiple(bitmap) ?? (reader.Decode(bitmap) is { } single ? [single] : []);
            // 2D-Codes zuerst – sie enthalten alle Angaben, 1D-Codes meist nur eine Nummer.
            return results
                .OrderBy(r => r.BarcodeFormat is BarcodeFormat.DATA_MATRIX or BarcodeFormat.QR_CODE or BarcodeFormat.PDF_417 ? 0 : 1)
                .Select(r => r.Text)
                .Where(t => !string.IsNullOrWhiteSpace(t))
                .Distinct()
                .ToList();
        }
        catch (Exception ex) when (ex is not UploadException)
        {
            logger.LogInformation("Foto konnte nicht ausgewertet werden: {Message}", ex.Message);
            return [];
        }
    }

    /// <summary>
    /// Dekodiert das Bild höchstens so groß wie nötig: Die Abmessungen werden vorab aus dem Dateikopf gelesen, JPEGs
    /// direkt verkleinert dekodiert (1/2, 1/4, 1/8), der Rest auf <see cref="MaxEdge"/> heruntergerechnet.
    /// </summary>
    private SKBitmap? Load(Stream image)
    {
        using var codec = SKCodec.Create(image);
        if (codec is null) return null;

        var (width, height) = (codec.Info.Width, codec.Info.Height);
        var edge = Math.Max(width, height);
        var size = edge > MaxEdge ? codec.GetScaledDimensions((float)MaxEdge / edge) : codec.Info.Size;
        if ((long)size.Width * size.Height > MaxDecodedPixels)
        {
            logger.LogInformation("Foto mit {Width} × {Height} Pixeln abgelehnt (zu groß zum Auswerten).", width, height);
            throw new UploadException(L("Das Bild ist mit {0} × {1} Pixeln zu groß zum Auswerten. Bitte ein normales Kamerafoto verwenden.",
                width, height));
        }

        var info = new SKImageInfo(size.Width, size.Height, SKColorType.Rgba8888, SKAlphaType.Premul);
        var decoded = new SKBitmap(info);
        var result = codec.GetPixels(info, decoded.GetPixels());
        if (result is not (SKCodecResult.Success or SKCodecResult.IncompleteInput))
        {
            decoded.Dispose();
            logger.LogInformation("Foto konnte nicht dekodiert werden: {Result}", result);
            return null;
        }

        if (Math.Max(size.Width, size.Height) <= MaxEdge) return decoded;
        using (decoded)
        {
            var scale = (float)MaxEdge / Math.Max(size.Width, size.Height);
            return decoded.Resize(new SKImageInfo((int)(size.Width * scale), (int)(size.Height * scale), SKColorType.Rgba8888, SKAlphaType.Premul),
                new SKSamplingOptions(SKFilterMode.Linear));
        }
    }
}
