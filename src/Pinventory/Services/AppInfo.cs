using Markdig;
using System.Reflection;
using System.Runtime.InteropServices;

namespace Pinventory.Services;

/// <summary>Version, Build und Laufzeitumgebung der App.</summary>
public static class AppInfo
{
    public const string Repository = "cuban8IO/pinventory";
    public const string RepositoryUrl = "https://github.com/" + Repository;
    public const string Website = "https://pinventory.cuban8io.net";

    private static readonly Assembly Assembly = typeof(AppInfo).Assembly;

    /// <summary>Vollständige Version, z.B. "1.0.0", "1.1.0-dev.42+3b01a8a…".</summary>
    public static string InformationalVersion { get; } =
        Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion ?? "0.0.0";

    /// <summary>Version ohne Commit, z.B. "1.0.0" oder "1.1.0-dev.42".</summary>
    public static string Version { get; } = InformationalVersion.Split('+')[0];

    /// <summary>Kurzer Commit-Hash, falls beim Build bekannt.</summary>
    public static string? Commit { get; } = InformationalVersion.Contains('+')
        ? InformationalVersion.Split('+')[1] is { Length: > 7 } c ? c[..7] : InformationalVersion.Split('+')[1]
        : null;

    public static bool IsDevBuild => Version.Contains("-dev", StringComparison.OrdinalIgnoreCase);

    public static DateTimeOffset? BuildDate { get; } =
        Assembly.GetCustomAttributes<AssemblyMetadataAttribute>().FirstOrDefault(a => a.Key == "BuildDate")?.Value is { } s
        && DateTimeOffset.TryParse(s, out var d) ? d : null;

    /// <summary>
    /// Wie die App betrieben wird – bestimmt die Update-Anleitung. Gesetzt über <c>PINVENTORY_DEPLOYMENT</c>
    /// (Docker-Image: "docker", LXC-/Linux-Installer: "lxc").
    /// </summary>
    public static string Deployment { get; } =
        Environment.GetEnvironmentVariable("PINVENTORY_DEPLOYMENT")?.Trim().ToLowerInvariant() is { Length: > 0 } v ? v : "manual";

    public static string Runtime => RuntimeInformation.FrameworkDescription;
    public static string OperatingSystem => RuntimeInformation.OSDescription;
}

/// <summary>Der eingebettete Changelog (CHANGELOG.md aus dem Repository) als HTML.</summary>
public static class Changelog
{
    private static readonly Lazy<string> Source = new(() =>
    {
        using var stream = typeof(Changelog).Assembly.GetManifestResourceStream("CHANGELOG.md");
        if (stream is null) return "";
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    });

    private static readonly Lazy<string> HtmlText = new(() =>
    {
        // Überschrift und Einleitung weglassen – die Seite hat eine eigene.
        var text = Source.Value;
        var first = text.IndexOf("\n## ", StringComparison.Ordinal);
        if (first >= 0) text = text[(first + 1)..];
        var pipeline = new MarkdownPipelineBuilder().UseAutoLinks().Build();
        return Markdown.ToHtml(text, pipeline);
    });

    public static string Html => HtmlText.Value;

    /// <summary>Release-Notizen von GitHub (Markdown) als HTML.</summary>
    public static string ToHtml(string markdown) =>
        Markdown.ToHtml(markdown ?? "", new MarkdownPipelineBuilder().UseAutoLinks().DisableHtml().Build());
}
