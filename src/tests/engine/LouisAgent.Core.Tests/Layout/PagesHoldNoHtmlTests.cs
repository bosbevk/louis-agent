using System.Text.RegularExpressions;

namespace LouisAgent.Core.Tests.Layout;

/// <summary>
/// Every page and view is the framework's controls given words and data (ADR 0125, amended): a site's, a framework
/// area's and a pack's. A raw HTML element lives only inside a control in <c>LouisAgent.Web/Controls/</c>, which the
/// theme styles, so no page grows a look of its own the theme doesn't reach.
/// </summary>
/// <remarks>
/// A ratchet, as <see cref="Sizes.FolderSizeTests"/> is: the files that still hold HTML are listed in
/// <c>PagesHoldNoHtml.pending.txt</c>, generated from the tree on 2026-11-27; a new one fails, and a listed one that
/// holds none any more fails too, so the list can only shrink. F7.1 empties it. A tag in lower case is HTML, a
/// component is named in capitals, as <c>NoMarkupTests</c> reads the framework's pages; a Razor comment is left out.
/// The document a site is served in (its <c>&lt;html&gt;</c>) is the page's shell, not a page, and is left out too.
/// </remarks>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0125-a-site-is-configured-framework-components.md">ADR 0125: every page is configured framework components</seealso>
public partial class PagesHoldNoHtmlTests
{
    /// <summary>
    /// Where pages and views are: the framework's web and areas, the sites, the packs' views, the demos.
    /// </summary>
    private static readonly string[] Roots = ["src/web", "src/site", "packs/web", "demos"];

    /// <summary>The one place a raw element may stand: the framework's controls.</summary>
    private const string Controls = "src/web/LouisAgent.Web/Controls/";

    /// <summary>The list of files that still hold HTML, beside this test.</summary>
    private static readonly string PendingFile =
        Path.Combine(TestPaths.RepoRoot, "src/tests/engine/LouisAgent.Core.Tests/Layout/PagesHoldNoHtml.pending.txt");

    /// <summary>
    /// An HTML tag opening: a <c>&lt;</c> and a lower-case letter. Matches <c>&lt;p class=</c>; not <c>&lt;Band</c>.
    /// </summary>
    [GeneratedRegex("<[a-z][a-z0-9]*[\\s>/]", RegexOptions.NonBacktracking)]
    private static partial Regex HtmlTag();

    /// <summary>
    /// A Razor comment, which may mention a tag. Matches <c>@* a &lt;p&gt; *@</c>; not <c>&lt;p&gt;</c>.
    /// </summary>
    [GeneratedRegex("@\\*.*?\\*@", RegexOptions.Singleline)]
    private static partial Regex RazorComment();

    /// <summary>No page or view outside the controls holds HTML, unless it is still on the list.</summary>
    [Test]
    public void NoPageOrView_HoldsHtml_UnlessStillPending()
    {
        var pending = Pending();
        var holding = HoldingHtml();

        Assert.Multiple(() =>
        {
            Assert.That(holding.Except(pending), Is.Empty,
                "a page or view with HTML: draw it with the framework's controls (ADR 0125)");
            Assert.That(pending.Except(holding), Is.Empty, "holds no HTML any more: take it off the list");
        });
    }

    /// <summary>The list names only real files, and none of the controls, which may hold HTML.</summary>
    [Test]
    public void ThePendingList_NamesNoControl() =>
        Assert.That(Pending().Where(file => file.StartsWith(Controls, StringComparison.Ordinal)), Is.Empty);

    /// <summary>Every page and view outside the controls whose text holds an HTML tag, repo-relative.</summary>
    private static HashSet<string> HoldingHtml() =>
        Roots.Select(root => Path.Combine(TestPaths.RepoRoot, root)).Where(Directory.Exists)
            .SelectMany(root => Directory.EnumerateFiles(root, "*.razor", SearchOption.AllDirectories))
            .Select(file => Path.GetRelativePath(TestPaths.RepoRoot, file).Replace('\\', '/'))
            .Where(file => !file.Contains("/bin/") && !file.Contains("/obj/"))
            .Where(file => !file.StartsWith(Controls, StringComparison.Ordinal))
            .Where(file => RazorComment().Replace(File.ReadAllText(Path.Combine(TestPaths.RepoRoot, file)), "") is var
                               text && HtmlTag().IsMatch(text) && !text.Contains("<html", StringComparison.Ordinal))
            .ToHashSet();

    /// <summary>The files the list still names.</summary>
    private static HashSet<string> Pending() =>
        File.Exists(PendingFile)
            ? File.ReadAllLines(PendingFile).Select(line => line.Trim())
                .Where(line => line.Length > 0 && !line.StartsWith('#')).ToHashSet()
            : [];
}
