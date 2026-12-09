using System.Security.Claims;
using System.Security.Cryptography;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;
using Pinventory.Data;

namespace Pinventory.Services.Auth;

/// <summary>
/// Erlaubt es, nach einer eigenen Passwort- oder 2FA-Änderung das Anmelde-Cookie zu erneuern, obwohl sich der
/// Sicherheitsstempel geändert hat. Dafür stellt die Kontoseite einen kurzlebigen, signierten Nachweis aus, der an
/// Konto, alten und neuen Stempel gebunden ist. Ein altes Cookie ohne diesen Nachweis (z.B. nach einem Passwort-Reset
/// durch den Admin) lässt sich damit nicht mehr verlängern.
/// </summary>
public sealed class StampRefresh(IDataProtectionProvider dataProtection, IOptions<IdentityOptions> identityOptions)
{
    public const string Path = "/account/refresh";
    public const string TokenParameter = "t";
    private static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(2);

    private readonly ITimeLimitedDataProtector protector =
        dataProtection.CreateProtector("Pinventory.Auth.StampRefresh").ToTimeLimitedDataProtector();

    private string StampClaimType => identityOptions.Value.ClaimsIdentity.SecurityStampClaimType;

    /// <summary>Adresse zum Erneuern des Cookies, nachdem der angemeldete Benutzer seinen Stempel selbst geändert hat.</summary>
    public string CreateUrl(ClaimsPrincipal principal, string userId, string currentStamp, string returnUrl)
    {
        var token = protector.Protect(Payload(userId, principal.FindFirstValue(StampClaimType), currentStamp), Lifetime);
        return $"{Path.TrimStart('/')}?returnUrl={Uri.EscapeDataString(returnUrl)}&{TokenParameter}={Uri.EscapeDataString(token)}";
    }

    /// <summary>
    /// True, wenn das Cookie erneuert werden darf: Sein Stempel ist aktuell, oder der Nachweis passt zu Konto,
    /// Cookie-Stempel und aktuellem Stempel.
    /// </summary>
    public bool MayRefresh(ClaimsPrincipal principal, string userId, string? currentStamp, string? token)
    {
        var principalStamp = principal.FindFirstValue(StampClaimType);
        if (principalStamp == currentStamp) return true;
        if (string.IsNullOrEmpty(token)) return false;
        try
        {
            var expected = Payload(userId, principalStamp, currentStamp);
            var actual = protector.Unprotect(token);
            return CryptographicOperations.FixedTimeEquals(
                System.Text.Encoding.UTF8.GetBytes(actual), System.Text.Encoding.UTF8.GetBytes(expected));
        }
        catch (CryptographicException)
        {
            return false;
        }
    }

    private static string Payload(string userId, string? oldStamp, string? newStamp) => $"{userId}\n{oldStamp}\n{newStamp}";
}

/// <summary>
/// Wie der Standard-Abgleich des Sicherheitsstempels, akzeptiert auf <see cref="StampRefresh.Path"/> aber zusätzlich
/// ein Cookie mit veraltetem Stempel, wenn ein gültiger Nachweis dabei ist. Sonst würde das Erneuern nach einer
/// Passwortänderung scheitern, sobald das Cookie älter als das Prüfintervall ist.
/// </summary>
internal sealed class StampRefreshValidator(IOptions<SecurityStampValidatorOptions> options, SignInManager<AppUser> signInManager,
    ILoggerFactory logger, StampRefresh refresh) : SecurityStampValidator<AppUser>(options, signInManager, logger)
{
    protected override async Task<AppUser?> VerifySecurityStamp(ClaimsPrincipal? principal)
    {
        var user = await base.VerifySecurityStamp(principal);
        if (user is not null || principal is null) return user;

        var http = SignInManager.Context;
        if (!http.Request.Path.Equals(StampRefresh.Path, StringComparison.OrdinalIgnoreCase)) return null;
        var users = SignInManager.UserManager;
        user = await users.GetUserAsync(principal);
        if (user is null) return null;
        var token = http.Request.Query[StampRefresh.TokenParameter].ToString();
        return refresh.MayRefresh(principal, user.Id, await users.GetSecurityStampAsync(user), token) ? user : null;
    }
}
