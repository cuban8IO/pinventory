using System.Collections.Concurrent;
using System.Globalization;

namespace Pinventory.Services;

/// <summary>
/// Übersetzung der Oberfläche. Schlüssel ist der deutsche Text; für Englisch gibt es ein Wörterbuch (<see cref="English"/>).
/// Die Sprache kommt aus der aktuellen UI-Kultur (Cookie, gesetzt über <c>/culture</c>); Standard ist Englisch.
/// In Razor-Komponenten: <c>@L("Speichern")</c>, mit Platzhaltern <c>@L("{0} Bauteile", count)</c>.
/// </summary>
public static partial class Loc
{
    public const string CookieName = ".Pinventory.Culture";
    public static readonly CultureInfo EnglishCulture = CultureInfo.GetCultureInfo("en-US");
    public static readonly CultureInfo GermanCulture = CultureInfo.GetCultureInfo("de-DE");
    public static readonly CultureInfo[] Supported = [EnglishCulture, GermanCulture];

    /// <summary>Texte ohne englische Übersetzung (nur zur Kontrolle in der Entwicklung).</summary>
    public static readonly ConcurrentDictionary<string, byte> MissingTranslations = new();

    public static bool IsGerman => CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "de";

    public static string Language => IsGerman ? "de" : "en";

    /// <summary>Übersetzt einen deutschen Text in die aktuelle Sprache.</summary>
    public static string L(string german)
    {
        if (IsGerman || string.IsNullOrEmpty(german)) return german;
        if (English.TryGetValue(german, out var english)) return english;
        MissingTranslations.TryAdd(german, 0);
        return german;
    }

    /// <summary>Übersetzt und setzt Platzhalter ({0}, {1} …) ein – Zahlen im Format der aktuellen Sprache.</summary>
    public static string L(string german, params object?[] args) =>
        string.Format(CultureInfo.CurrentCulture, L(german), args);

    /// <summary>Einzahl/Mehrzahl: <c>Plural(n, "{0} Teil", "{0} Teile")</c>.</summary>
    public static string Plural(int count, string singular, string plural) =>
        L(count == 1 ? singular : plural, count);

    /// <summary>Anzeigename eines Enum-Werts (Schlüssel ist der deutsche Name, z.B. "Planung").</summary>
    public static string EnumText<TEnum>(TEnum value) where TEnum : struct, System.Enum =>
        EnumNames.TryGetValue(value.ToString(), out var german) ? L(german) : L(value.ToString());

    /// <summary>Enum-Namen, deren Anzeige vom Bezeichner abweicht.</summary>
    private static readonly Dictionary<string, string> EnumNames = new()
    {
        ["Kommissioniert"] = "kommissioniert",
        ["ImLager"] = "im Lager",
        ["Fehlt"] = "fehlt",
        ["Beschaffen"] = "beschaffen",
    };
}
