using System.Text.RegularExpressions;

namespace LouisAgent.Core.Tests.Comments;

/// <summary>
/// A comment in the C# says what the code is, never how it came to be (ADR 0050): no test says how it was first
/// run, and no comment names the feature, fix or cleanup that made it, unless its file is still on the list.
/// </summary>
/// <remarks>
/// A ratchet, as <see cref="Layout.PagesHoldNoHtmlTests"/> is: the files whose comments still name an id are listed in
/// <c>CommentsSayWhatIs.pending.txt</c>, generated from the tree; a new one fails, and a listed one that names none
/// any more fails too, so the list can only shrink. An id inside <c>&lt;c&gt;</c> is an example of what an id looks
/// like, not history, and is left out.
/// </remarks>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0050-summaries-like-a-person.md">ADR 0050: summaries like a person</seealso>
public partial class CommentsSayWhatIsTests
{
    /// <summary>The words a test used to say how it was first run.</summary>
    private static readonly string[] HowItWasFirstRun = ["Written first", "the red run"];

    /// <summary>The list of files whose comments still name an id, beside this test.</summary>
    private static readonly string PendingFile = Path.Combine(TestPaths.RepoRoot,
        "src/tests/engine/LouisAgent.Core.Tests/Comments/CommentsSayWhatIs.pending.txt");

    /// <summary>A comment line, a summary's or a step's. Matches <c>/// A cache</c> and <c>// Then</c>.</summary>
    [GeneratedRegex(@"^\s*//", RegexOptions.NonBacktracking)]
    private static partial Regex CommentLine();

    /// <summary>
    /// A feature's, a fix's or a cleanup's id. Matches <c>FX277</c> and <c>F18.4</c>; not the <c>F1</c> in <c>PDF1</c>.
    /// </summary>
    [GeneratedRegex(@"(?<![A-Za-z0-9])(?:FX|F|CL)\d+(?:\.\d+)*")]
    private static partial Regex Id();

    /// <summary>Code set in a comment, where an id is an example. Matches <c>&lt;c&gt;F169.7&lt;/c&gt;</c>.</summary>
    [GeneratedRegex("<c>.*?</c>")]
    private static partial Regex CodeInComment();

    /// <summary>No comment says how its test was first run.</summary>
    [Test]
    public void NoComment_SaysHowItsTestWasFirstRun()
    {
        var telling = Sources()
            .Where(source => Comments(source.Text).Any(line => HowItWasFirstRun.Any(line.Contains)))
            .Select(source => source.Path);

        Assert.That(telling, Is.Empty, "the failing run goes in the step's explanation, never in the test");
    }

    /// <summary>No comment names the id that made it, unless its file is still on the list.</summary>
    [Test]
    public void NoComment_NamesAnId_UnlessStillPending()
    {
        var pending = Pending();
        var naming = NamingAnId();

        Assert.Multiple(() =>
        {
            Assert.That(naming.Except(pending), Is.Empty,
                "a comment names an id: say what the code is, the history is the commit's (ADR 0050)");
            Assert.That(pending.Except(naming), Is.Empty, "names no id any more: take it off the list");
        });
    }

    /// <summary>Every C# file whose comments name an id outside <c>&lt;c&gt;</c>, repo-relative.</summary>
    private static HashSet<string> NamingAnId() =>
    [
        .. Sources()
            .Where(source => Comments(source.Text).Any(line => Id().IsMatch(CodeInComment().Replace(line, ""))))
            .Select(source => source.Path)
    ];

    /// <summary>The comment lines of a file.</summary>
    private static IEnumerable<string> Comments(string text) =>
        text.Split('\n').Where(line => CommentLine().IsMatch(line));

    /// <summary>Every C# file in the repo, what a build wrote left out.</summary>
    private static IEnumerable<(string Path, string Text)> Sources() => ProjectSources.Of("");

    /// <summary>The files the list still names.</summary>
    private static HashSet<string> Pending() =>
        File.Exists(PendingFile)
            ? File.ReadAllLines(PendingFile).Select(line => line.Trim())
                .Where(line => line.Length > 0 && !line.StartsWith('#')).ToHashSet()
            : [];
}
