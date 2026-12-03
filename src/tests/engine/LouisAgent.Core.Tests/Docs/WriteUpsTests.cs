using System.Text.RegularExpressions;
using LouisAgent.Core.Tests.Sizes;

namespace LouisAgent.Core.Tests.Docs;

/// <summary>
/// Nothing is finished until what it taught is written down: every done feature and cleanup is named in a write-up
/// (Louis, 2026-11-13). A fix's record is its row in the fixes table, with its symptom and its cause.
/// </summary>
/// <remarks>
/// A ratchet, as <see cref="FileSizeTests"/>. The rule was there in words and write-ups were still skipped, so the
/// ones owed on the day the test arrived are listed, a new row in the work log with no write-up fails, and a listed
/// one that has its write-up fails too until it is taken off. The list can only shrink.
/// </remarks>
public partial class WriteUpsTests
{
    /// <summary>The done features and cleanups no write-up names yet; none is added, each goes when written.</summary>
    private static readonly HashSet<string> WriteUpsOwed =
    [
        "CL1", "CL2", "CL4", "CL5", "CL6", "CL7", "CL8", "CL9", "CL10", "CL13", "CL28", "CL30", "CL31", "CL32",
        "CL33", "CL56", "CL57", "CL58", "CL60.1", "CL60.2", "CL60.3", "CL60.4", "CL60.5", "F25", "F26", "F29",
        "F35.8", "F48.2", "F53.1", "F53.2", "F59.9", "F105", "F106.3.1", "F106.3.2", "F110", "F113", "F115", "F116",
        "F117"
    ];

    /// <summary>
    /// An id in running text: finds <c>F61.5</c> in <c>F61.5: a passkey keeps…</c> and <c>CL15</c> in
    /// <c>(CL15).</c>, never the <c>F1</c> inside <c>PDF1</c>.
    /// </summary>
    [GeneratedRegex(@"(?<![A-Za-z0-9])(?:FX|F|CL)\d+(?:\.\d+)*")]
    private static partial Regex Ids();

    /// <summary>
    /// A feature or cleanup is written up when a write-up names it. A parent is written up through its children,
    /// since each child has its own.
    /// </summary>
    [Test]
    public void EveryDoneFeatureAndCleanup_IsNamedInAWriteUp_UnlessStillOwed()
    {
        var done = WorkLogTests.Done().Where(id => !id.StartsWith("FX", StringComparison.Ordinal)).ToHashSet();
        var named = NamedInAWriteUp();
        var writtenUp = done.Where(id => named.Contains(id) || named.Any(n => n.StartsWith(id + '.'))).ToHashSet();

        var missing = done.Except(writtenUp).Except(WriteUpsOwed).Order().ToList();
        var written = WriteUpsOwed.Intersect(writtenUp).Order().ToList();

        Assert.Multiple(() =>
        {
            Assert.That(missing, Is.Empty,
                "A finished feature or cleanup has its section in its skill's write-up in src/docs/learning/ " +
                "(Finishing a feature, step 9):\n  " + string.Join(" ", missing));
            Assert.That(written, Is.Empty,
                "Has its write-up now: remove from WriteUpsOwed so the list only shrinks:\n  " +
                string.Join(" ", written));
        });
    }

    /// <summary>
    /// Every id a write-up names. The list of write-ups (the README) is an index, so it doesn't count.
    /// </summary>
    private static HashSet<string> NamedInAWriteUp() =>
    [
        .. LearningFolders()
            .SelectMany(folder => Directory.EnumerateFiles(folder, "*.md"))
            .Where(file => Path.GetFileName(file) != "README.md")
            .SelectMany(file => Ids().Matches(File.ReadAllText(file)).Select(m => m.Value))
    ];

    /// <summary>Write-ups live with what they are about: the framework's, the packs' and each demo's.</summary>
    private static IEnumerable<string> LearningFolders()
    {
        string root = TestPaths.RepoRoot;
        var demos = Directory.EnumerateDirectories(Path.Combine(root, "demos"))
            .Select(demo => Path.Combine(demo, "docs"));

        return demos.Append(Path.Combine(root, "src", "docs")).Append(Path.Combine(root, "packs", "docs"))
            .Select(docs => Path.Combine(docs, "learning"))
            .Where(Directory.Exists);
    }
}
