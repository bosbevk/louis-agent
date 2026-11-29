using System.Text.RegularExpressions;

namespace LouisAgent.Web.Tests.Rules.Styles;

/// <summary>
/// A control that draws one of the frame's icons turns its name into a class, <c>i-coin</c>, and a stylesheet draws
/// that class. A name no stylesheet draws gives an empty mask, a box filled with the accent colour, and no build
/// notices (FX260: the coin and the pulse went with Puls's stylesheet while the framework still named them).
/// </summary>
/// <remarks>Regular expressions, since the names are read out of markup and Sass (ADR 0057).</remarks>
public partial class FrameIconsTests
{
    /// <summary>Where the markup and the styles are: the framework, the packs' web views and the demos.</summary>
    private static readonly string[] Roots = ["src", "packs", "demos"];

    /// <summary>
    /// A control turning a parameter into an icon's class: matches <c>i-@Icon</c> and gives <c>Icon</c>.
    /// </summary>
    [GeneratedRegex(@"\bi-@([A-Za-z]+)\b", RegexOptions.NonBacktracking)]
    private static partial Regex DrawsAnIcon();

    /// <summary>A stylesheet drawing an icon: matches <c>.i-coin {</c> and gives <c>coin</c>.</summary>
    [GeneratedRegex(@"\.i-([a-z][a-z-]*)\s*\{", RegexOptions.NonBacktracking)]
    private static partial Regex DrawnIcon();

    /// <summary>The repository's files of one kind, the builds' own left out.</summary>
    private static IEnumerable<string> Files(string pattern) =>
        Roots.SelectMany(root => Directory.EnumerateFiles(Path.Combine(TestPaths.RepoRoot, root), pattern,
                SearchOption.AllDirectories))
            .Where(file => !file.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}")
                           && !file.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}")
                           && !file.Contains(
                               $"{Path.DirectorySeparatorChar}node_modules{Path.DirectorySeparatorChar}"));

    /// <summary>Each control that draws an icon, by its file's name, with the parameter that names the icon.</summary>
    private static IReadOnlyList<(string Control, string Parameter)> IconControls(IReadOnlyList<string> markup) =>
        markup.SelectMany(file => DrawsAnIcon().Matches(File.ReadAllText(file))
                .Select(match => (Path.GetFileNameWithoutExtension(file), match.Groups[1].Value)))
            .Distinct()
            .ToList();

    /// <summary>Every icon a page names by a fixed word, with the file that names it.</summary>
    private static IEnumerable<(string Name, string File)> NamedIcons(IReadOnlyList<string> markup)
    {
        var controls = IconControls(markup);
        foreach (string file in markup)
        {
            string text = File.ReadAllText(file);
            foreach (var (control, parameter) in controls)
            {
                // The control's tag, then its parameter given a plain word; a name worked out with @ is left out.
                var named = new Regex($@"<{control}\b[^<]*?\b{parameter}=""([a-z][a-z-]*)""",
                    RegexOptions.NonBacktracking);
                foreach (Match match in named.Matches(text))
                    yield return (match.Groups[1].Value, Path.GetRelativePath(TestPaths.RepoRoot, file));
            }
        }
    }

    /// <summary>Every icon a page names is drawn by a stylesheet.</summary>
    [Test]
    public void EveryIconAPageNames_IsDrawn()
    {
        var markup = Files("*.razor").ToList();
        var drawn = Files("*.scss").Concat(Files("*.css"))
            .SelectMany(file => DrawnIcon().Matches(File.ReadAllText(file)).Select(match => match.Groups[1].Value))
            .ToHashSet();

        var missing = NamedIcons(markup).Where(icon => !drawn.Contains(icon.Name))
            .Select(icon => $"{icon.Name} in {icon.File}").Distinct().ToList();

        Assert.That(missing, Is.Empty);
    }
}
