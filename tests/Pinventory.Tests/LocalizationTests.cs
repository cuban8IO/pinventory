using System.Reflection;
using System.Text.RegularExpressions;
using Pinventory.Services;

namespace Pinventory.Tests;

/// <summary>
/// Jeder deutsche Text, der in den Quellen über L(…) bzw. Plural(…) übersetzt wird, braucht einen Eintrag im englischen
/// Wörterbuch – sonst erscheint er in der englischen Oberfläche auf Deutsch.
/// </summary>
public partial class LocalizationTests
{
    private static readonly Dictionary<string, string> English = (Dictionary<string, string>)typeof(Loc)
        .GetField("English", BindingFlags.NonPublic | BindingFlags.Static)!.GetValue(null)!;

    // L("…") bzw. Loc.L("…") – nicht x.L(…); der Text als C#-Literal mit Escapes.
    [GeneratedRegex(@"(?<![\w.])(?:Loc\.)?L\(\s*""((?:[^""\\]|\\.)*)""")]
    private static partial Regex LCall();

    // Plural(n, "…", "…")
    [GeneratedRegex(@"\bPlural\([^,()]+,\s*""((?:[^""\\]|\\.)*)""\s*,\s*""((?:[^""\\]|\\.)*)""")]
    private static partial Regex PluralCall();

    [GeneratedRegex(@"\{(\d+)(?:[,:][^}]*)?\}")]
    private static partial Regex Placeholder();

    private static string SourceRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "Pinventory.slnx"))) dir = dir.Parent;
        return Path.Combine(dir?.FullName ?? throw new InvalidOperationException("Pinventory.slnx not found"), "src", "Pinventory");
    }

    private static string Unescape(string literal) => Regex.Unescape(literal.Replace("\\\"", "\""));

    private static IEnumerable<(string File, string Text)> TranslatedTexts()
    {
        var root = SourceRoot();
        var files = Directory.EnumerateFiles(root, "*.razor", SearchOption.AllDirectories)
            .Concat(Directory.EnumerateFiles(root, "*.cs", SearchOption.AllDirectories))
            .Where(f => !f.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}")
                        && !f.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}")
                        && !f.Contains($"{Path.DirectorySeparatorChar}Migrations{Path.DirectorySeparatorChar}")
                        && Path.GetFileName(f) != "English.cs");
        foreach (var file in files)
        {
            // Kommentare (u.a. Beispiele in XML-Doku) sind keine Oberflächentexte.
            var source = string.Join('\n', File.ReadLines(file).Where(l => !l.TrimStart().StartsWith("//")));
            var name = Path.GetRelativePath(root, file);
            foreach (Match m in LCall().Matches(source)) yield return (name, Unescape(m.Groups[1].Value));
            foreach (Match m in PluralCall().Matches(source))
            {
                yield return (name, Unescape(m.Groups[1].Value));
                yield return (name, Unescape(m.Groups[2].Value));
            }
        }
    }

    [Fact]
    public void Sources_contain_translated_texts()
    {
        // Schutz davor, dass die Suche selbst nichts mehr findet und der nächste Test dadurch immer grün ist.
        Assert.True(TranslatedTexts().Count() > 500);
    }

    [Fact]
    public void Every_text_has_an_english_translation()
    {
        var missing = TranslatedTexts()
            .Where(t => t.Text.Length > 0 && !English.ContainsKey(t.Text))
            .Select(t => $"{t.File}: \"{t.Text}\"")
            .Distinct().Order().ToList();

        Assert.True(missing.Count == 0, "Missing English translations:\n" + string.Join("\n", missing));
    }

    [Fact]
    public void Translations_keep_the_placeholders()
    {
        static string Indexes(string s) =>
            string.Join(",", Placeholder().Matches(s).Select(m => int.Parse(m.Groups[1].Value)).Distinct().Order());

        var broken = English.Where(e => Indexes(e.Key) != Indexes(e.Value))
            .Select(e => $"\"{e.Key}\" → \"{e.Value}\"").ToList();

        Assert.True(broken.Count == 0, "Placeholders differ:\n" + string.Join("\n", broken));
    }
}
