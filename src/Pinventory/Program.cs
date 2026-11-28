using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.FileProviders;
using MudBlazor;
using MudBlazor.Services;
using Pinventory.Components;
using Pinventory.Data;
using Pinventory.Services;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents();

builder.Services.AddMudServices(config =>
{
    config.SnackbarConfiguration.PositionClass = Defaults.Classes.Position.BottomRight;
    config.SnackbarConfiguration.VisibleStateDuration = 3000;
    config.SnackbarConfiguration.ShowCloseIcon = true;
});

// Mouser-Schlüssel aus den User-Secrets – auch außerhalb der Entwicklungsumgebung (lokale App).
builder.Configuration.AddUserSecrets<Program>(optional: true);
builder.Services.Configure<MouserOptions>(builder.Configuration.GetSection("Mouser"));
builder.Services.AddHttpClient<MouserClient>(client =>
{
    client.BaseAddress = new Uri("https://api.mouser.com/api/v1/");
    client.Timeout = TimeSpan.FromSeconds(15);
});

// Datenblätter und Produktbilder: Download und lokale Ablage im Ordner "files".
builder.Services.AddHttpClient("files", client =>
{
    client.Timeout = TimeSpan.FromSeconds(30);
    client.DefaultRequestHeaders.UserAgent.ParseAdd("Pinventory/1.0");
});
builder.Services.AddSingleton(sp => new FileStore(
    sp.GetRequiredService<IWebHostEnvironment>(),
    sp.GetRequiredService<IHttpClientFactory>().CreateClient("files"),
    sp.GetRequiredService<ILogger<FileStore>>()));
builder.Services.AddSingleton<MouserImport>();
builder.Services.AddHostedService<MouserNightlyRefresh>();

builder.Services.AddDbContextFactory<PinventoryDbContext>(options =>
    options.UseSqlite(builder.Configuration.GetConnectionString("Pinventory")));

var app = builder.Build();

// Datenbank anlegen bzw. auf den neuesten Stand bringen.
using (var scope = app.Services.CreateScope())
{
    var factory = scope.ServiceProvider.GetRequiredService<IDbContextFactory<PinventoryDbContext>>();
    using var db = factory.CreateDbContext();
    db.Database.Migrate();
}

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
    app.UseHsts();
}
app.UseStatusCodePagesWithReExecute("/not-found", createScopeForStatusCodePages: true);

// Lokal gespeicherte Datenblätter und Bilder unter /files/…
var fileStore = app.Services.GetRequiredService<FileStore>();
Directory.CreateDirectory(fileStore.Root);
app.UseStaticFiles(new StaticFileOptions { FileProvider = new PhysicalFileProvider(fileStore.Root), RequestPath = "/files" });

app.UseAntiforgery();

app.MapStaticAssets();
app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode();

app.Run();
