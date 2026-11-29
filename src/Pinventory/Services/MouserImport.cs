using Microsoft.EntityFrameworkCore;
using Pinventory.Data;

namespace Pinventory.Services;

/// <summary>
/// Überträgt Mouser-Daten in eine Ausführung: Status, Bestand, Lieferzeit, Preisstaffeln (mit Verlauf),
/// lädt Bild und Datenblatt herunter und merkt sich Kategorie-Zuordnungen.
/// </summary>
public class MouserImport(IDbContextFactory<PinventoryDbContext> dbFactory, IServiceScopeFactory scopes, FileStore files,
    ILogger<MouserImport> logger)
{
    /// <summary>Neue Preise werden höchstens alle 20 Stunden gespeichert – außer sie haben sich geändert.</summary>
    private static readonly TimeSpan SnapshotInterval = TimeSpan.FromHours(20);

    /// <summary>Übernimmt einen Mouser-Treffer. Bild und Datenblatt werden anschließend im Hintergrund geladen.</summary>
    public async Task ApplyAsync(int variantId, MouserPart part, CancellationToken ct = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var variant = await db.PartVariants.FirstOrDefaultAsync(v => v.Id == variantId, ct);
        if (variant is null) return;

        variant.MouserPartNumber ??= Blank(part.MouserPartNumber);
        variant.Manufacturer ??= Blank(part.Manufacturer);
        variant.PartNumber ??= Blank(part.ManufacturerPartNumber);
        variant.DatasheetUrl ??= part.DataSheetUrl;

        var now = DateTime.UtcNow;
        variant.Mouser = new MouserInfo
        {
            Category = part.Category,
            ProductUrl = part.ProductUrl,
            ImageUrl = part.ImageUrl,
            LifecycleStatus = part.LifecycleStatus,
            SuggestedReplacement = part.SuggestedReplacement,
            RohsStatus = part.RohsStatus,
            MinOrderQuantity = part.MinOrderQuantity,
            OrderMultiple = part.OrderMultiple,
            Packaging = part.Packaging,
            StandardPackQuantity = part.StandardPackQuantity,
            InStock = part.InStock,
            LeadTime = part.LeadTime,
            OnOrder = part.OnOrder,
            UnitWeightKg = part.UnitWeightKg,
            CountryOfOrigin = part.CountryOfOrigin,
            Compliance = part.Compliance,
            Currency = part.PriceBreaks.FirstOrDefault()?.Currency,
            CheckedAt = now,
        };

        // Preisverlauf: neue Momentaufnahme, wenn sich etwas geändert hat oder die letzte älter als ~1 Tag ist.
        if (part.PriceBreaks.Count > 0)
        {
            var last = await db.PriceSnapshots.Where(p => p.PartVariantId == variantId)
                .OrderByDescending(p => p.CapturedAt).Select(p => p.CapturedAt).FirstOrDefaultAsync(ct);
            var lastPrices = last == default ? [] : await db.PriceSnapshots
                .Where(p => p.PartVariantId == variantId && p.CapturedAt == last)
                .ToDictionaryAsync(p => p.BreakQuantity, p => p.Price, ct);
            var changed = part.PriceBreaks.Count != lastPrices.Count
                          || part.PriceBreaks.Any(b => !lastPrices.TryGetValue(b.Quantity, out var old) || Math.Abs(old - b.Price) > 0.00001m);
            if (last == default || changed || now - last > SnapshotInterval)
            {
                foreach (var b in part.PriceBreaks)
                    db.PriceSnapshots.Add(new PriceSnapshot
                    {
                        PartVariantId = variantId, BreakQuantity = b.Quantity, Price = b.Price, Currency = b.Currency, CapturedAt = now,
                    });
            }
        }

        await db.SaveChangesAsync(ct);
        if (variant.ImageFile is null || variant.DatasheetFile is null)
            _ = Task.Run(() => DownloadFilesAsync(variantId));
    }

    /// <summary>Fragt die Ausführung neu bei Mouser ab (über die Bestellnummer). False, wenn nichts gefunden wurde.</summary>
    public async Task<bool> RefreshAsync(int variantId, CancellationToken ct = default)
    {
        string? number;
        await using (var db = await dbFactory.CreateDbContextAsync(ct))
            number = await db.PartVariants.Where(v => v.Id == variantId).Select(v => v.MouserPartNumber).FirstOrDefaultAsync(ct);
        if (string.IsNullOrWhiteSpace(number)) return false;

        using var scope = scopes.CreateScope();
        var mouser = scope.ServiceProvider.GetRequiredService<MouserClient>();
        var part = await mouser.GetByPartNumberAsync(number, bypassCache: true, ct);
        if (part is null) return false;
        await ApplyAsync(variantId, part, ct);
        return true;
    }

    /// <summary>Merkt sich, zu welcher eigenen Kategorie eine Mouser-Kategorie gehört.</summary>
    public async Task RememberCategoryAsync(string? mouserCategory, int? categoryId, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(mouserCategory) || categoryId is null) return;
        var name = mouserCategory.Trim();
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var mapping = await db.CategoryMappings.FirstOrDefaultAsync(m => m.MouserCategory == name, ct);
        if (mapping is null) db.CategoryMappings.Add(new CategoryMapping { MouserCategory = name, CategoryId = categoryId.Value });
        else mapping.CategoryId = categoryId.Value;
        await db.SaveChangesAsync(ct);
    }

    /// <summary>Lädt fehlendes Produktbild und Datenblatt herunter (Fehler werden still ignoriert).</summary>
    public async Task DownloadFilesAsync(int variantId)
    {
        try
        {
            await using var db = await dbFactory.CreateDbContextAsync();
            var variant = await db.PartVariants.FirstOrDefaultAsync(v => v.Id == variantId);
            if (variant is null) return;

            if (variant.ImageFile is null && variant.Mouser?.ImageUrl is { } image)
                variant.ImageFile = await files.DownloadAsync(variantId, image, "bild", pdfOnly: false);
            if (variant.DatasheetFile is null && variant.DatasheetUrl is { } sheet)
                variant.DatasheetFile = await files.DownloadAsync(variantId, sheet, "datenblatt", pdfOnly: true);
            await db.SaveChangesAsync();
        }
        catch (Exception ex)
        {
            logger.LogWarning("Dateien für Ausführung {Id} nicht geladen: {Message}", variantId, ex.Message);
        }
    }

    /// <summary>
    /// Aktualisiert Ausführungen mit Bestand oder Mindestbestand, deren Mouser-Daten älter als <paramref name="maxAge"/> sind.
    /// </summary>
    public async Task<int> RefreshDueAsync(int limit, TimeSpan maxAge, CancellationToken ct)
    {
        List<int> due;
        await using (var db = await dbFactory.CreateDbContextAsync(ct))
        {
            var cutoff = DateTime.UtcNow - maxAge;
            due = await db.PartVariants
                .Where(v => v.MouserPartNumber != null && v.MouserPartNumber != "")
                .Where(v => v.Stock.Any(s => s.Quantity > 0) || v.MinQuantity > 0)
                .Where(v => v.Mouser == null || v.Mouser.CheckedAt == null || v.Mouser.CheckedAt < cutoff)
                .OrderBy(v => v.Mouser!.CheckedAt)
                .Select(v => v.Id)
                .Take(limit)
                .ToListAsync(ct);
        }

        var refreshed = 0;
        foreach (var id in due)
        {
            ct.ThrowIfCancellationRequested();
            if (await RefreshAsync(id, ct)) refreshed++;
        }
        return refreshed;
    }

    private static string? Blank(string? s) => string.IsNullOrWhiteSpace(s) ? null : s.Trim();
}

/// <summary>Aktualisiert jede Nacht (03:00 Uhr) Preise und Verfügbarkeit bei Mouser – gedrosselt und begrenzt.</summary>
public class MouserNightlyRefresh(MouserImport import, IServiceScopeFactory scopes, IConfiguration config,
    ILogger<MouserNightlyRefresh> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        // Einstellungen werden bei jedem Durchlauf neu gelesen – Änderungen auf der Einstellungsseite gelten ohne Neustart.
        while (!stoppingToken.IsCancellationRequested)
        {
            var hour = Math.Clamp(config.GetValue(UserSettings.NightlyHour, 3), 0, 23);
            var now = DateTime.Now;
            var next = now.Date.AddHours(hour);
            if (next <= now) next = next.AddDays(1);
            // Höchstens eine Stunde am Stück warten, damit eine geänderte Uhrzeit rechtzeitig greift.
            var wait = next - now;
            if (wait > TimeSpan.FromHours(1))
            {
                await Task.Delay(TimeSpan.FromHours(1), stoppingToken);
                continue;
            }
            await Task.Delay(wait, stoppingToken);

            if (!config.GetValue(UserSettings.NightlyRefresh, true)) continue;
            var limit = Math.Max(1, config.GetValue(UserSettings.NightlyLimit, 200));

            using (var scope = scopes.CreateScope())
                if (!scope.ServiceProvider.GetRequiredService<MouserClient>().IsConfigured) continue;

            try
            {
                var count = await import.RefreshDueAsync(limit, TimeSpan.FromHours(20), stoppingToken);
                logger.LogInformation("Nächtliche Mouser-Aktualisierung: {Count} Ausführungen aktualisiert.", count);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogWarning("Nächtliche Mouser-Aktualisierung fehlgeschlagen: {Message}", ex.Message);
            }
        }
    }
}
