using Microsoft.AspNetCore.Identity;
using Pinventory.Data;

namespace Pinventory.Services.Auth;

public static class AccountHelper
{
    public static async Task MarkLoginAsync(UserManager<AppUser> users, string userName)
    {
        if (await users.FindByNameAsync(userName) is not { } user) return;
        user.LastLoginAt = DateTime.UtcNow;
        await users.UpdateAsync(user);
    }

    /// <summary>Fehlermeldungen von Identity in der aktuellen Sprache.</summary>
    public static IEnumerable<string> Describe(IdentityResult result) => result.Errors.Select(e => e.Code switch
    {
        "DuplicateUserName" => L("Diesen Benutzernamen gibt es schon."),
        "InvalidUserName" => L("Der Benutzername darf nur Buchstaben, Ziffern und - . _ @ + enthalten."),
        "PasswordTooShort" => L("Das Passwort muss mindestens 8 Zeichen lang sein."),
        "PasswordMismatch" => L("Das aktuelle Passwort stimmt nicht."),
        "UserAlreadyInRole" => L("Der Benutzer hat diese Rolle schon."),
        _ => e.Description,
    });

    /// <summary>Authenticator-Schlüssel in Vierergruppen, z.B. "abcd efgh …" – leichter abzutippen.</summary>
    public static string FormatKey(string key) =>
        string.Join(' ', Enumerable.Range(0, (key.Length + 3) / 4).Select(i => key.Substring(i * 4, Math.Min(4, key.Length - i * 4)))).ToLowerInvariant();

    /// <summary>otpauth-URI für den QR-Code der Authenticator-App.</summary>
    public static string AuthenticatorUri(string userName, string key) =>
        $"otpauth://totp/{Uri.EscapeDataString("Pinventory")}:{Uri.EscapeDataString(userName)}?secret={key}&issuer=Pinventory&digits=6";
}
