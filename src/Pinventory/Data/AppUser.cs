using Microsoft.AspNetCore.Identity;

namespace Pinventory.Data;

/// <summary>Benutzerkonto für die Anmeldung (Benutzername, Passwort, optional 2FA per Authenticator-App).</summary>
public class AppUser : IdentityUser
{
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? LastLoginAt { get; set; }
}

/// <summary>Rollen und Richtlinien der Anmeldung.</summary>
public static class Roles
{
    /// <summary>Darf Einstellungen ändern, Benutzer verwalten und Sicherungen laden.</summary>
    public const string Admin = "Admin";

    /// <summary>Richtlinie: angemeldet (bzw. immer erfüllt, wenn die Anmeldung abgeschaltet ist).</summary>
    public const string UserPolicy = "User";

    /// <summary>Richtlinie: Administrator (bzw. immer erfüllt, wenn die Anmeldung abgeschaltet ist).</summary>
    public const string AdminPolicy = "Admin";
}
