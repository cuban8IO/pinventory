using System.Security.Claims;
using System.Security.Cryptography;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.Components.Server;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using Pinventory.Data;

namespace Pinventory.Services.Auth;

/// <summary>
/// Anmeldung mit Benutzername und Passwort (ASP.NET Core Identity), optional mit 2FA per Authenticator-App.
/// Abschaltbar über <c>Pinventory:Auth:Enabled=false</c> – z.B. hinter einem Reverse-Proxy mit eigener Anmeldung.
/// </summary>
public static class AuthSetup
{
    public const string EnabledKey = "Pinventory:Auth:Enabled";
    public const string CookieName = ".Pinventory.Auth";

    public static bool IsEnabled(IConfiguration config) => config.GetValue(EnabledKey, true);

    public static void AddPinventoryAuth(this WebApplicationBuilder builder, AppPaths paths)
    {
        var enabled = IsEnabled(builder.Configuration);
        builder.Services.AddSingleton<SetupCode>();

        // Schlüssel für Anmelde-Cookies im Datenordner – sonst ist man nach jedem Container-Neustart abgemeldet.
        builder.Services.AddDataProtection()
            .PersistKeysToFileSystem(new DirectoryInfo(Path.Combine(paths.DataDirectory, "keys")))
            .SetApplicationName("Pinventory");

        builder.Services.AddCascadingAuthenticationState();
        builder.Services.AddScoped<AuthenticationStateProvider, RevalidatingAuthStateProvider>();

        builder.Services.AddAuthentication(options =>
            {
                options.DefaultScheme = IdentityConstants.ApplicationScheme;
                options.DefaultSignInScheme = IdentityConstants.ExternalScheme;
            })
            .AddIdentityCookies();

        builder.Services.ConfigureApplicationCookie(options =>
        {
            options.Cookie.Name = CookieName;
            options.Cookie.HttpOnly = true;
            options.Cookie.SameSite = SameSiteMode.Lax;
            options.LoginPath = "/account/login";
            options.LogoutPath = "/account/logout";
            options.AccessDeniedPath = "/account/access-denied";
            options.ExpireTimeSpan = TimeSpan.FromDays(30);
            options.SlidingExpiration = true;
        });

        builder.Services.AddIdentityCore<AppUser>(options =>
            {
                // Lange Passwörter statt Sonderzeichen-Regeln (NIST SP 800-63B).
                options.Password.RequiredLength = 8;
                options.Password.RequireDigit = false;
                options.Password.RequireLowercase = false;
                options.Password.RequireUppercase = false;
                options.Password.RequireNonAlphanumeric = false;
                options.Password.RequiredUniqueChars = 1;
                options.Lockout.MaxFailedAccessAttempts = 5;
                options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(5);
                options.Lockout.AllowedForNewUsers = true;
                options.User.RequireUniqueEmail = false;
                options.User.AllowedUserNameCharacters = "abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789-._@+";
                options.SignIn.RequireConfirmedAccount = false;
                options.Tokens.AuthenticatorIssuer = "Pinventory";
            })
            .AddRoles<IdentityRole>()
            .AddEntityFrameworkStores<PinventoryDbContext>()
            .AddSignInManager()
            .AddDefaultTokenProviders();

        // Abgleich des Sicherheitsstempels, der auf /account/refresh den Nachweis der Kontoseite kennt.
        builder.Services.AddSingleton<StampRefresh>();
        builder.Services.Replace(ServiceDescriptor.Scoped<ISecurityStampValidator, StampRefreshValidator>());

        builder.Services.AddAuthorizationBuilder()
            .AddPolicy(Roles.UserPolicy, policy =>
            {
                if (enabled) policy.RequireAuthenticatedUser();
                else policy.RequireAssertion(_ => true);
            })
            .AddPolicy(Roles.AdminPolicy, policy =>
            {
                if (enabled) policy.RequireRole(Roles.Admin);
                else policy.RequireAssertion(_ => true);
            });
    }

    /// <summary>
    /// Middleware nach <c>UseAuthentication</c>: schützt die lokal gespeicherten Dateien (Datenblätter, Bilder) unter /files.
    /// </summary>
    public static void UseProtectedFiles(this WebApplication app)
    {
        if (!IsEnabled(app.Configuration)) return;
        app.Use(async (context, next) =>
        {
            if (context.Request.Path.StartsWithSegments("/files") && context.User.Identity?.IsAuthenticated != true)
            {
                context.Response.StatusCode = StatusCodes.Status401Unauthorized;
                return;
            }
            await next();
        });
    }

    public static void MapAccountEndpoints(this WebApplication app)
    {
        // Abmelden – als Formular-POST mit Antiforgery-Token.
        app.MapPost("/account/logout", async (SignInManager<AppUser> signIn, HttpContext http) =>
        {
            await signIn.SignOutAsync();
            return Results.LocalRedirect("/account/login");
        }).AllowAnonymous();

        // Nach eigener Passwort- oder 2FA-Änderung: Anmelde-Cookie mit neuem Sicherheitsstempel ausstellen.
        // Nur mit aktuellem Stempel oder dem Nachweis der Kontoseite – ein altes Cookie (z.B. nach einem
        // Passwort-Reset durch den Admin) wird stattdessen abgemeldet.
        app.MapGet(StampRefresh.Path, async (SignInManager<AppUser> signIn, UserManager<AppUser> users, StampRefresh refresh,
            ClaimsPrincipal principal, string? returnUrl, [FromQuery(Name = StampRefresh.TokenParameter)] string? token) =>
        {
            var user = await users.GetUserAsync(principal);
            if (user is null || !refresh.MayRefresh(principal, user.Id, await users.GetSecurityStampAsync(user), token))
            {
                await signIn.SignOutAsync();
                return Results.LocalRedirect("/account/login");
            }
            await signIn.RefreshSignInAsync(user);
            return Results.LocalRedirect(IsLocal(returnUrl) ? returnUrl! : "/account");
        }).RequireAuthorization(Roles.UserPolicy);
    }

    /// <summary>
    /// Pfad auf dieser Seite, zu dem weitergeleitet werden darf – dieselben Regeln wie <c>Results.LocalRedirect</c>,
    /// das sonst mit einer Ausnahme (Fehler 500) abbricht: kein <c>//host</c>, kein <c>/\host</c>, keine Steuerzeichen.
    /// </summary>
    public static bool IsLocal(string? url) =>
        !string.IsNullOrEmpty(url) && url.StartsWith('/') && !url.StartsWith("//") && !url.StartsWith("/\\")
        && !url.Any(char.IsControl);

    /// <summary>
    /// Notfall-Befehl: <c>Pinventory reset-password &lt;benutzer&gt; [--disable-2fa]</c> setzt ein neues zufälliges Passwort,
    /// entsperrt das Konto und schaltet auf Wunsch 2FA ab. Liefert false, wenn kein solcher Befehl angegeben ist.
    /// </summary>
    public static async Task<bool> RunCommandAsync(WebApplication app, string[] args)
    {
        if (args.Length > 0 && args[0] == "setup-code") return await PrintSetupCodeAsync(app);
        if (args.Length == 0 || args[0] != "reset-password") return false;
        if (args.Length < 2)
        {
            Console.Error.WriteLine("Usage: Pinventory reset-password <username> [--disable-2fa]");
            Environment.ExitCode = 2;
            return true;
        }

        using var scope = app.Services.CreateScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();
        var user = await users.FindByNameAsync(args[1]);
        if (user is null)
        {
            Console.Error.WriteLine($"User '{args[1]}' not found. Existing users: {string.Join(", ", users.Users.Select(u => u.UserName))}");
            Environment.ExitCode = 1;
            return true;
        }

        var password = GeneratePassword();
        await users.RemovePasswordAsync(user);
        var result = await users.AddPasswordAsync(user, password);
        if (!result.Succeeded)
        {
            Console.Error.WriteLine(string.Join(" ", result.Errors.Select(e => e.Description)));
            Environment.ExitCode = 1;
            return true;
        }
        await users.SetLockoutEndDateAsync(user, null);
        await users.ResetAccessFailedCountAsync(user);
        if (args.Contains("--disable-2fa"))
        {
            await users.SetTwoFactorEnabledAsync(user, false);
            await users.ResetAuthenticatorKeyAsync(user);
        }
        await users.UpdateSecurityStampAsync(user);
        Console.WriteLine($"New password for '{user.UserName}': {password}");
        if (args.Contains("--disable-2fa")) Console.WriteLine("Two-factor authentication has been turned off.");
        Console.WriteLine("Please change it after signing in (account menu: 'Account & security').");
        return true;
    }

    /// <summary>
    /// Beim Serverstart: Gibt es noch kein Konto, den Einrichtungscode ins Log schreiben; sonst einen übrig gebliebenen löschen.
    /// </summary>
    public static async Task PrepareSetupCodeAsync(WebApplication app)
    {
        using var scope = app.Services.CreateScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();
        var setupCode = app.Services.GetRequiredService<SetupCode>();
        if (await users.Users.AnyAsync())
        {
            setupCode.Remove();
            return;
        }
        if (!IsEnabled(app.Configuration)) return;
        app.Logger.LogWarning(
            "No account exists yet. Open /account/setup to create the administrator and enter this setup code: {SetupCode} " +
            "(also in {SetupCodeFile})", setupCode.GetOrCreate(), setupCode.FilePath);
    }

    /// <summary>Befehl <c>Pinventory setup-code</c>: zeigt den Einrichtungscode, solange es noch kein Konto gibt.</summary>
    private static async Task<bool> PrintSetupCodeAsync(WebApplication app)
    {
        using var scope = app.Services.CreateScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();
        if (await users.Users.AnyAsync())
        {
            Console.Error.WriteLine("Setup is already done – sign in with an existing account (or use reset-password).");
            Environment.ExitCode = 1;
            return true;
        }
        Console.WriteLine($"Setup code: {app.Services.GetRequiredService<SetupCode>().GetOrCreate()}");
        return true;
    }

    /// <summary>Zufälliges, gut abtippbares Passwort, z.B. "kx7q-m2pd-a9tr-w4hz".</summary>
    public static string GeneratePassword()
    {
        const string chars = "abcdefghjkmnpqrstuvwxyz23456789";
        var groups = Enumerable.Range(0, 4).Select(_ =>
            new string(Enumerable.Range(0, 4).Select(_ => chars[RandomNumberGenerator.GetInt32(chars.Length)]).ToArray()));
        return string.Join('-', groups);
    }
}

/// <summary>
/// Prüft in der laufenden Verbindung alle 30 Minuten, ob das Konto noch gültig ist (z.B. Passwort geändert, gelöscht).
/// </summary>
internal sealed class RevalidatingAuthStateProvider(ILoggerFactory loggerFactory, IServiceScopeFactory scopeFactory,
    IOptions<IdentityOptions> options) : RevalidatingServerAuthenticationStateProvider(loggerFactory)
{
    protected override TimeSpan RevalidationInterval => TimeSpan.FromMinutes(30);

    protected override async Task<bool> ValidateAuthenticationStateAsync(AuthenticationState state, CancellationToken ct)
    {
        if (state.User.Identity?.IsAuthenticated != true) return true;
        await using var scope = scopeFactory.CreateAsyncScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();
        var user = await users.GetUserAsync(state.User);
        if (user is null) return false;
        if (!users.SupportsUserSecurityStamp) return true;
        var principalStamp = state.User.FindFirstValue(options.Value.ClaimsIdentity.SecurityStampClaimType);
        return principalStamp == await users.GetSecurityStampAsync(user);
    }
}
