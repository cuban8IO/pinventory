using SkiaSharp;
using ZXing;
using ZXing.Common;
using ZXing.SkiaSharp;

namespace Pinventory.Services.Scanning;

/// <summary>
/// Liest DataMatrix-, QR- und Code-128-Codes aus einem Foto (z.B. vom Handy). Funktioniert in jedem Browser –
/// auch ohne HTTPS und ohne BarcodeDetector-Unterstützung (iPhone, Firefox).
/// </summary>
public sealed class BarcodeImageDecoder(ILogger<BarcodeImageDecoder> logger)
{
    private const int MaxEdge = 2000;

    public List<string> Decode(Stream image)
    {
        try
        {
            using var original = SKBitmap.Decode(image);
            if (original is null) return [];
            using var bitmap = Downscale(original);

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
        catch (Exception ex)
        {
            logger.LogInformation("Foto konnte nicht ausgewertet werden: {Message}", ex.Message);
            return [];
        }
    }

    private static SKBitmap Downscale(SKBitmap source)
    {
        var edge = Math.Max(source.Width, source.Height);
        if (edge <= MaxEdge) return source.Copy();
        var scale = (float)MaxEdge / edge;
        return source.Resize(new SKImageInfo((int)(source.Width * scale), (int)(source.Height * scale)), new SKSamplingOptions(SKFilterMode.Linear));
    }
}
