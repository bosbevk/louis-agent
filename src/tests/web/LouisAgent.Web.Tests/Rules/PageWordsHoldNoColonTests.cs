using System.Text.RegularExpressions;

namespace LouisAgent.Web.Tests.Rules;

/// <summary>
/// The words a page hands a control hold no colon and no semicolon: two clauses are two sentences. This reads the
/// fixed words in markup, a control's <c>Text</c>, <c>Lead</c>, <c>Title</c>, <c>Label</c>, <c>Hint</c> or
/// <c>Summary</c> given as plain words, in the framework, the sites, the packs and the demos (FX265: "Not read: the
/// admin key, or the API." stood on five admin cards). Words worked out in code are held by their own tests.
/// </summary>
/// <remarks>A regular expression, since the words are read out of markup (ADR 0057).</remarks>
public partial class PageWordsHoldNoColonTests
{
    /// <summary>Where the markup is: the framework and its sites, the packs' web views and the demos.</summary>
    private static readonly string[] Roots = ["src", "packs", "demos"];

    /// <summary>
    /// Fixed words handed to a control that break in the middle: matches <c>Text="Not read: the key."</c> and
    /// <c>Lead="One thing; another."</c>, but not <c>Text="@Words"</c> or <c>Title="Read the key."</c>.
    /// </summary>
    [GeneratedRegex(@"\b(?:Text|Lead|Title|Label|Hint|Summary)=""[^""@{]*[:;] [^""]*""",
        RegexOptions.NonBacktracking)]
    private static partial Regex BrokenWords();

    /// <summary>Every page and component, the builds' own left out.</summary>
    private static IEnumerable<string> Markup() =>
        Roots.SelectMany(root => Directory.EnumerateFiles(Path.Combine(TestPaths.RepoRoot, root), "*.razor",
                SearchOption.AllDirectories))
            .Where(file => !file.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}")
                           && !file.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}"));

    /// <summary>No fixed words in markup hold a colon or a semicolon.</summary>
    [Test]
    public void FixedWordsInMarkup_HoldNoColonAndNoSemicolon()
    {
        var broken = Markup().SelectMany(file => BrokenWords().Matches(File.ReadAllText(file))
                .Select(match => $"{Path.GetRelativePath(TestPaths.RepoRoot, file)} {match.Value}"))
            .ToList();

        Assert.That(broken, Is.Empty);
    }
}
