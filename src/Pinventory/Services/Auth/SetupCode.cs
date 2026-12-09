using System.Security.Cryptography;
using System.Text;

namespace Pinventory.Services.Auth;

/// <summary>
/// Einmaliger Einrichtungscode für das erste Konto. Ohne ihn könnte jeder, der die App vor dem Besitzer erreicht,
/// sich zum Administrator machen (Docker und LXC lauschen auf allen Netzwerkschnittstellen).
/// Der Code liegt in <c>setup-code.txt</c> im Datenordner, damit der laufende Server, der Befehl
/// <c>Pinventory setup-code</c> und die Installer denselben Code sehen; er wird nach der Einrichtung gelöscht.
/// </summary>
public sealed class SetupCode(AppPaths paths)
{
    public const string FileName = "setup-code.txt";

    private readonly object fileLock = new();

    /// <summary>Hält die Prüfung "gibt es schon ein Konto?" und das Anlegen zusammen – sonst entstünden zwei Admins.</summary>
    public SemaphoreSlim CreateLock { get; } = new(1, 1);

    public string FilePath => Path.Combine(paths.DataDirectory, FileName);

    /// <summary>Liest den Code aus der Datei oder erzeugt einen neuen.</summary>
    public string GetOrCreate()
    {
        lock (fileLock)
        {
            if (File.Exists(FilePath) && File.ReadAllText(FilePath).Trim() is { Length: > 0 } existing) return existing;

            var code = AuthSetup.GeneratePassword();
            File.WriteAllText(FilePath, code + "\n");
            // Nur für den Dienstbenutzer lesbar.
            if (!OperatingSystem.IsWindows()) File.SetUnixFileMode(FilePath, UnixFileMode.UserRead | UnixFileMode.UserWrite);
            return code;
        }
    }

    /// <summary>Vergleicht in konstanter Zeit; Groß/klein, Leerzeichen und Bindestriche sind egal.</summary>
    public bool Matches(string? input)
    {
        var expected = Encoding.UTF8.GetBytes(Normalize(GetOrCreate()));
        var actual = Encoding.UTF8.GetBytes(Normalize(input));
        return CryptographicOperations.FixedTimeEquals(expected, actual);
    }

    public void Remove()
    {
        lock (fileLock)
        {
            if (File.Exists(FilePath)) File.Delete(FilePath);
        }
    }

    private static string Normalize(string? s) =>
        new((s ?? "").Where(char.IsLetterOrDigit).Select(char.ToLowerInvariant).ToArray());
}
