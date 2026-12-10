using System.IO.Compression;
using System.Net;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Localization;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.FileProviders;
using MudBlazor;
using MudBlazor.Services;
using Pinventory.Components;
using Pinventory.Data;
using Pinventory.Services;
using Pinventory.Services.Auth;

var builder = WebApplication.CreateBuilder(args);

// Datenordner (Datenbank, Dateien, Einstellungen, Zertifikate) – in Docker/LXC z.B. /data bzw. /var/lib/pinventory.
var paths = AppPaths.FromConfiguration(builder.Configuration, builder.Environment.ContentRootPath);
builder.Services.AddSingleton(paths);

// Mouser-Schlüssel aus den User-Secrets – auch außerhalb der Entwicklungsumgebung (lokale App).
builder.Configuration.AddUserSecrets<Program>(optional: true);
// Einstellungen aus der App zuletzt, damit sie Vorrang haben.
builder.Configuration.AddJsonFile(paths.SettingsFile, optional: true, reloadOnChange: true);

builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents();

// Anmeldung mit Benutzername, Passwort und optional 2FA.
builder.AddPinventoryAuth(paths);

builder.Services.AddMudServices(config =>
{
    config.SnackbarConfiguration.PositionClass = Defaults.Classes.Position.BottomRight;
    config.SnackbarConfiguration.VisibleStateDuration = 3000;
    config.SnackbarConfiguration.ShowCloseIcon = true;
});

builder.Services.Configure<MouserOptions>(builder.Configuration.GetSection("Mouser"));
builder.Services.AddHttpClient<MouserClient>(client =>
{
    client.BaseAddress = new Uri("https://api.mouser.com/api/v1/");
    client.Timeout = TimeSpan.FromSeconds(15);
});

// Datenblätter und Produktbilder: Download und lokale Ablage im Ordner "files".
// Nur ins öffentliche Internet – die Adressen können Nutzer frei eintragen.
builder.Services.AddHttpClient("files", client =>
{
    client.Timeout = TimeSpan.FromSeconds(30);
    client.DefaultRequestHeaders.UserAgent.ParseAdd($"Pinventory/{AppInfo.Version.Split('-')[0]}");
}).ConfigurePrimaryHttpMessageHandler(PublicNetwork.CreateHandler);
builder.Services.AddHttpClient("github", UpdateService.ConfigureClient);
builder.Services.AddSingleton(sp => new FileStore(
    paths,
    sp.GetRequiredService<IHttpClientFactory>().CreateClient("files"),
    sp.GetRequiredService<ILogger<FileStore>>()));
builder.Services.AddSingleton<MouserImport>();
builder.Services.AddHostedService<MouserNightlyRefresh>();
builder.Services.AddSingleton<UserSettings>();
builder.Services.AddSingleton<CertificateService>();
builder.Services.AddSingleton<UpdateService>();
builder.Services.AddSingleton<Pinventory.Services.Scanning.BarcodeImageDecoder>();
builder.Services.AddScoped<Pinventory.Services.Scanning.ScanService>();

var connectionString = builder.Configuration.GetConnectionString("Pinventory") is { Length: > 0 } cs ? cs : paths.DefaultConnectionString;
builder.Services.AddDbContextFactory<PinventoryDbContext>(options => options.UseSqlite(connectionString)
    // Mouser-Angaben teilen sich die Tabelle mit der Ausführung – leere Angaben ergeben bewusst null.
    .ConfigureWarnings(w => w.Ignore(Microsoft.EntityFrameworkCore.Diagnostics.RelationalEventId.OptionalDependentWithoutIdentifyingPropertyWarning)));

// HTTPS mit dem Zertifikat aus den Einstellungen – zusätzlich zu den HTTP-Adressen.
builder.WebHost.ConfigureKestrel((context, kestrel) => HttpsSetup.Configure(context.Configuration, paths, kestrel));

var app = builder.Build();

// Datenbank anlegen bzw. auf den neuesten Stand bringen.
using (var scope = app.Services.CreateScope())
{
    var factory = scope.ServiceProvider.GetRequiredService<IDbContextFactory<PinventoryDbContext>>();
    using var db = factory.CreateDbContext();
    var fresh = !db.Database.GetAppliedMigrations().Any();
    db.Database.Migrate();
    // Neue Datenbank: Startdaten (Kategorien, Eigenschaften, Bauformen) in der gewählten Sprache – Standard Englisch.
    if (fresh && !string.Equals(app.Configuration["Pinventory:StarterDataLanguage"], "de", StringComparison.OrdinalIgnoreCase))
        await StarterData.TranslateAsync(db, "en");
}

// Rolle "Admin" anlegen; Befehle wie "reset-password" ausführen statt den Server zu starten.
using (var scope = app.Services.CreateScope())
{
    var roles = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();
    if (!await roles.RoleExistsAsync(Roles.Admin)) await roles.CreateAsync(new IdentityRole(Roles.Admin));
}
if (await AuthSetup.RunCommandAsync(app, args)) return;
await AuthSetup.PrepareSetupCodeAsync(app);

if (!app.Environment.IsDevelopment())
{
    // Kein HSTS: Die App läuft im Heimnetz oft parallel per HTTP und HTTPS auf verschiedenen Ports.
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
}
// Sprache: Standard Englisch, gewählt über Cookie (Menü in der Kopfzeile) oder ?culture=de-DE.
var localization = new RequestLocalizationOptions()
    .SetDefaultCulture(Loc.EnglishCulture.Name)
    .AddSupportedCultures(Loc.Supported.Select(c => c.Name).ToArray())
    .AddSupportedUICultures(Loc.Supported.Select(c => c.Name).ToArray());
localization.RequestCultureProviders =
[
    new QueryStringRequestCultureProvider(),
    new CookieRequestCultureProvider { CookieName = Loc.CookieName },
];
app.UseRequestLocalization(localization);

app.UseStatusCodePagesWithReExecute("/not-found", createScopeForStatusCodePages: true);

app.UseAuthentication();
app.UseAuthorization();
app.UseProtectedFiles();

// Lokal gespeicherte Datenblätter und Bilder unter /files/…
var fileStore = app.Services.GetRequiredService<FileStore>();
Directory.CreateDirectory(fileStore.Root);
app.UseStaticFiles(new StaticFileOptions { FileProvider = new PhysicalFileProvider(fileStore.Root), RequestPath = "/files" });

app.UseAntiforgery();

// Sicherung: Datenbank (konsistente Kopie per VACUUM INTO), Dateien und Einstellungen als ZIP.
app.MapGet("/api/backup", async () =>
{
    var temp = Path.Combine(Path.GetTempPath(), $"pinventory-backup-{Guid.NewGuid():N}");
    var db = temp + ".db";
    var zipFile = temp + ".zip";
    try
    {
        await using (var connection = new SqliteConnection(connectionString))
        {
            await connection.OpenAsync();
            await using var command = connection.CreateCommand();
            command.CommandText = "VACUUM INTO $path";
            command.Parameters.AddWithValue("$path", db);
            await command.ExecuteNonQueryAsync();
        }
        SqliteConnection.ClearAllPools();
        using (var zip = ZipFile.Open(zipFile, ZipArchiveMode.Create))
        {
            zip.CreateEntryFromFile(db, "pinventory.db");
            if (File.Exists(paths.SettingsFile)) zip.CreateEntryFromFile(paths.SettingsFile, "pinventory.settings.json");
            foreach (var dir in new[] { paths.FilesDirectory, paths.CertificatesDirectory }.Where(Directory.Exists))
                foreach (var file in Directory.EnumerateFiles(dir, "*", SearchOption.AllDirectories))
                    zip.CreateEntryFromFile(file, Path.GetRelativePath(paths.DataDirectory, file).Replace('\\', '/'));
        }
        // Die ZIP-Datei wird nach dem Senden gelöscht (FileOptions.DeleteOnClose).
        var stream = new FileStream(zipFile, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete, 81920,
            FileOptions.DeleteOnClose | FileOptions.Asynchronous);
        return Results.File(stream, "application/zip", $"pinventory-backup-{DateTime.Now:yyyy-MM-dd-HHmm}.zip");
    }
    finally
    {
        if (File.Exists(db)) File.Delete(db);
    }
}).RequireAuthorization(Roles.AdminPolicy);

// Entwicklung: Texte ohne englische Übersetzung auflisten.
if (app.Environment.IsDevelopment())
    app.MapGet("/api/i18n/missing", () => Loc.MissingTranslations.Keys.Order());

// Sprache wechseln: Cookie setzen und zur Seite zurück.
app.MapGet("/culture", (HttpContext http, string? lang, string? returnUrl) =>
{
    var culture = lang == "de" ? Loc.GermanCulture : Loc.EnglishCulture;
    http.Response.Cookies.Append(Loc.CookieName, CookieRequestCultureProvider.MakeCookieValue(new RequestCulture(culture)),
        new CookieOptions { Expires = DateTimeOffset.UtcNow.AddYears(2), IsEssential = true, SameSite = SameSiteMode.Lax, Path = "/" });
    return Results.LocalRedirect(string.IsNullOrEmpty(returnUrl) || !returnUrl.StartsWith('/') ? "/" : returnUrl);
}).AllowAnonymous();

// Öffentlicher Teil des HTTPS-Zertifikats – zum Vertrauen auf Handy oder PC.
app.MapGet("/api/certificate.crt", (CertificateService certificates) =>
    certificates.ExportPublicPem() is { } pem
        ? Results.File(System.Text.Encoding.ASCII.GetBytes(pem), "application/x-x509-ca-cert", "pinventory.crt")
        : Results.NotFound()).AllowAnonymous();

app.MapAccountEndpoints();
app.MapStaticAssets();
app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode();

app.Run();

/// <summary>Richtet die Kestrel-Endpunkte ein, wenn HTTPS in den Einstellungen aktiviert ist.</summary>
internal static class HttpsSetup
{
    public static void Configure(IConfiguration config, AppPaths paths, Microsoft.AspNetCore.Server.Kestrel.Core.KestrelServerOptions kestrel)
    {
        if (!config.GetValue(UserSettings.HttpsEnabled, false)) return;
        var file = config[UserSettings.HttpsCertificate];
        if (string.IsNullOrWhiteSpace(file)) return;
        var chain = new System.Security.Cryptography.X509Certificates.X509Certificate2Collection();
        var cert = CertificateService.Load(Path.IsPathRooted(file) ? file : Path.Combine(paths.DataDirectory, file),
            config[UserSettings.HttpsPassword], chain);
        if (cert is null)
        {
            Console.Error.WriteLine("HTTPS ist aktiviert, aber das Zertifikat lässt sich nicht laden – die App läuft nur per HTTP.");
            return;
        }

        // Sobald ein Endpunkt im Code festgelegt wird, ignoriert Kestrel ASPNETCORE_URLS – die HTTP-Adressen also übernehmen.
        var urls = (config["urls"] ?? "").Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        var httpCount = 0;
        foreach (var url in urls)
        {
            if (!Uri.TryCreate(url.Replace("://*", "://0.0.0.0").Replace("://+", "://0.0.0.0"), UriKind.Absolute, out var uri)
                || uri.Scheme != "http") continue;
            if (uri.Host is "localhost") kestrel.ListenLocalhost(uri.Port);
            else if (IPAddress.TryParse(uri.Host, out var ip)) kestrel.Listen(ip, uri.Port);
            else kestrel.ListenAnyIP(uri.Port);
            httpCount++;
        }
        if (httpCount == 0)
        {
            var ports = (config["http_ports"] ?? "").Split(';', ',').Select(p => int.TryParse(p.Trim(), out var n) ? n : 0).Where(n => n > 0).ToList();
            foreach (var port in ports.DefaultIfEmpty(5285)) kestrel.ListenAnyIP(port);
        }

        var httpsPort = config.GetValue(UserSettings.HttpsPort, UserSettings.DefaultHttpsPort);
        // Zwischenzertifikate mitschicken – ohne sie melden Clients bei CA-signierten Zertifikaten eine unvollständige Kette
        // (im Offline-LAN können sie die fehlenden Zertifikate auch nicht nachladen). Unter Windows schickt Schannel die
        // Kette nur mit, wenn sie bei einer vertrauenswürdigen Stammzertifizierungsstelle endet.
        kestrel.ListenAnyIP(httpsPort, listen => listen.UseHttps(new Microsoft.AspNetCore.Server.Kestrel.Https.HttpsConnectionAdapterOptions
        {
            ServerCertificate = cert,
            ServerCertificateChain = chain.Count > 0 ? chain : null,
        }));
    }
}
