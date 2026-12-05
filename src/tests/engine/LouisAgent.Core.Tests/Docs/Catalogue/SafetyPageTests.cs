using System.Text.RegularExpressions;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace LouisAgent.Core.Tests.Docs.Catalogue;

/// <summary>
/// The safety page is the list of the framework's guards: each has an id, and names the test that holds it, or says
/// it is a gap. A guard that loses its id or its test, or a test that is renamed away, fails here.
/// </summary>
/// <remarks>
/// A ratchet, as <see cref="WriteUpsTests"/> is: the guards no test holds yet are listed, and a listed one that gains
/// its test fails until it is taken off. Whether a test truly holds its guard is a person's review; this only keeps
/// the page from quietly losing its references.
/// </remarks>
public partial class SafetyPageTests
{
    /// <summary>The guards no test holds yet; none is added, and each goes when its test is named.</summary>
    private static readonly HashSet<string> Gaps =
    [
        "WS4", "PR3", "HK3"
    ];

    /// <summary>The attributes that make a method a test NUnit runs.</summary>
    private static readonly HashSet<string> TestMarks = ["Test", "TestCase", "TestCaseSource"];

    /// <summary>
    /// The folders that hold the repo's tests: the framework's, the packs' and each demo's, never what a run left.
    /// </summary>
    private static readonly string[] TestRoots =
        ["src/tests", "packs/tests", "demos/louis-agent/tests", "demos/starter/tests"];

    /// <summary>The folders the code a guard lives in sits under.</summary>
    private static readonly string[] SourceRoots = ["src", "packs", "demos"];

    /// <summary>Where a path on the page is read from when it names none of the source roots.</summary>
    private const string EngineFolder = "src/engine";

    /// <summary>The folders a build writes, which hold copies, not the code.</summary>
    private static readonly HashSet<string> BuildFolders = ["bin", "obj", "node_modules"];

    /// <summary>A section's two letters and a number: <c>AP1</c>, <c>HK12</c>, never <c>A1</c> or <c>ap1</c>.</summary>
    [GeneratedRegex("^[A-Z]{2}[0-9]+$")]
    private static partial Regex IdShape();

    /// <summary>Each guard on the page can be named by an id of its own.</summary>
    [Test]
    public void EveryGuard_HasItsOwnId()
    {
        var guards = SafetyGuard.Parse(File.ReadAllText(SafetyGuard.PagePath));

        var withoutId = guards.Where(guard => !IdShape().IsMatch(guard.Id)).Select(guard => guard.Feature);
        var repeated = guards.GroupBy(guard => guard.Id).Where(ids => ids.Count() > 1).Select(ids => ids.Key);

        Assert.Multiple(() =>
        {
            Assert.That(guards, Is.Not.Empty, "the safety page has no tables");
            Assert.That(withoutId, Is.Empty, "a guard has no id, such as AP1, in its table's Id column");
            Assert.That(repeated, Is.Empty, "two guards share an id");
        });
    }

    /// <summary>Each guard names a real test that holds it, or is on the list of gaps, which only shrinks.</summary>
    [Test]
    public void EveryGuard_NamesTheTestThatHoldsIt_OrIsAKnownGap()
    {
        var guards = SafetyGuard.Parse(File.ReadAllText(SafetyGuard.PagePath));
        var tests = FindTestMethods();

        var unread = guards.Where(IsUnread).Select(guard => $"{guard.Id}: '{guard.HeldBy}'");
        var missing = guards.SelectMany(guard => guard.Tests.Where(test => !tests.Contains(test))
            .Select(test => $"{guard.Id}: {test}"));
        var gaps = guards.Where(guard => guard.HeldBy == SafetyGuard.Gap).Select(guard => guard.Id).ToHashSet();

        Assert.Multiple(() =>
        {
            Assert.That(unread, Is.Empty,
                "Held by is a test in code font as `Class.Method`, 'gap', or 'planned' for a planned guard");
            Assert.That(missing, Is.Empty, "a named test is no [Test] method in the repo's tests");
            Assert.That(gaps.Except(Gaps).Order(), Is.Empty,
                "a new guard needs its test; the list of gaps only shrinks");
            Assert.That(Gaps.Except(gaps).Order(), Is.Empty, "has its test now: take it off Gaps");
        });
    }

    /// <summary>A guard's cells are read by their columns' names, and a missing column reads empty.</summary>
    [TestCase("| Id | Feature | Status | Held by |\n|---|---|---|---|\n| AP1 | A | Built | `T.M` |", "AP1", "`T.M`")]
    [TestCase("| Feature | Status |\n|---|---|\n| A | Built |", "", "")]
    public void AGuard_IsReadByItsColumnNames(string page, string id, string heldBy)
    {
        var guard = SafetyGuard.Parse(page).Single();

        Assert.That((guard.Id, guard.HeldBy), Is.EqualTo((id, heldBy)));
    }

    /// <summary>
    /// Each file or folder a guard says it lives in is still there, so the page can't point at moved code.
    /// </summary>
    [Test]
    public void EveryGuard_LivesWhereItsPathsSay()
    {
        var guards = SafetyGuard.Parse(File.ReadAllText(SafetyGuard.PagePath));
        var repoPaths = ListRepoPaths();

        var missing = guards.SelectMany(guard => FindMissing(guard, repoPaths));

        Assert.That(missing, Is.Empty,
            "a path in Where it lives is no file or folder of src, packs or demos where the page's rule puts it");
    }

    /// <summary>
    /// A path is found only where the page's rule puts it: from the repo's root, or under src/engine. A bare file
    /// name is the one file of that name, never one that only ends the same way.
    /// </summary>
    [Test]
    public void APathIsFound_OnlyWhereThePagesRulePutsIt()
    {
        const string page = """
                            | Id | Feature | Status | Where it lives | Held by |
                            |---|---|---|---|---|
                            | AP1 | A | Built | `LouisAgent.Core/Agent/ToolGate.cs`, `LouisAgent.Core/Agent/` | gap |
                            | AP2 | B | Built | `LouisAgent.Acp/Permissions/` | gap |
                            | AP3 | C | Built | `src/hosts/LouisAgent.Acp/Permissions/`, `ToolGate.cs` | gap |
                            | AP4 | D | Built | `Twice.cs`, `Gate.cs`, `Gone.cs` | gap |
                            """;
        HashSet<string> repoPaths =
        [
            "src/engine/LouisAgent.Core/Agent", "src/engine/LouisAgent.Core/Agent/ToolGate.cs",
            "src/hosts/LouisAgent.Acp/Permissions", "src/a/Twice.cs", "src/b/Twice.cs"
        ];

        var missing = SafetyGuard.Parse(page).SelectMany(guard => FindMissing(guard, repoPaths));

        Assert.That(missing,
            Is.EqualTo(new[]
            {
                "AP2: LouisAgent.Acp/Permissions/", "AP4: Twice.cs names 2 files", "AP4: Gate.cs", "AP4: Gone.cs"
            }));
    }

    /// <summary>
    /// A path is a code span with a slash or a file's extension; a type's or a project's name is not.
    /// </summary>
    [TestCase("`LouisAgent.Core/Agent/Approvals/`, `ToolGate.cs`", "LouisAgent.Core/Agent/Approvals/|ToolGate.cs")]
    [TestCase("each stack's `docker/up.ps1`, the API's `GitRunner`", "docker/up.ps1")]
    [TestCase("`LouisAgent.Api`, `ProcessRunner.CreateStartInfo`", "")]
    [TestCase("see [the engine](engine.md#skills)", "")]
    public void AGuard_NamesItsPathsInCodeFont(string whereItLives, string paths)
    {
        var guard = new SafetyGuard("AP1", "A", "Built", "gap", whereItLives);

        Assert.That(string.Join('|', guard.Paths), Is.EqualTo(paths));
    }

    /// <summary>The paths a guard names that aren't where the page's rule puts them, each with why.</summary>
    private static IEnumerable<string> FindMissing(SafetyGuard guard, IReadOnlySet<string> repoPaths) =>
        guard.Paths.Select(path => WhyMissing(path, repoPaths))
            .OfType<string>()
            .Select(why => $"{guard.Id}: {why}");

    /// <summary>
    /// Nothing when the path is where the page says, else the path, and how many files a bare name matched when it
    /// wasn't one.
    /// </summary>
    private static string? WhyMissing(string path, IReadOnlySet<string> repoPaths)
    {
        string exact = path.TrimEnd('/');
        if (!exact.Contains('/'))
        {
            int held = repoPaths.Count(held => held.EndsWith($"/{exact}", StringComparison.Ordinal));
            return held switch
            {
                1 => null,
                0 => path,
                _ => $"{path} names {held} files"
            };
        }

        // The page's rule: a path is under src/engine unless it names another of the roots.
        bool fromTheRoot = SourceRoots.Any(root => exact.StartsWith($"{root}/", StringComparison.Ordinal));
        return repoPaths.Contains(fromTheRoot ? exact : $"{EngineFolder}/{exact}") ? null : path;
    }

    /// <summary>
    /// Every file and folder under the source roots, from the repo's root, never what a build left, a link, or a
    /// clone kept inside the repo.
    /// </summary>
    private static HashSet<string> ListRepoPaths()
    {
        HashSet<string> paths = [];
        Stack<string> folders = new(SourceRoots.Select(root => Path.Combine(TestPaths.RepoRoot, root)));
        while (folders.Count > 0)
        {
            string folder = folders.Pop();
            paths.Add(Path.GetRelativePath(TestPaths.RepoRoot, folder).Replace('\\', '/'));
            foreach (string file in Directory.EnumerateFiles(folder))
                paths.Add(Path.GetRelativePath(TestPaths.RepoRoot, file).Replace('\\', '/'));

            // A build's folders repeat the source's names, a link may loop, and a clone's own .git marks files
            // that aren't the repo's.
            foreach (var child in new DirectoryInfo(folder).EnumerateDirectories()
                         .Where(child => !BuildFolders.Contains(child.Name) && child.LinkTarget is null &&
                                         !Directory.Exists(Path.Combine(child.FullName, ".git"))))
                folders.Push(child.FullName);
        }

        return paths;
    }

    /// <summary>A cell that is no test, no gap and no planned mark, or says planned of a built guard.</summary>
    private static bool IsUnread(SafetyGuard guard) =>
        guard.HeldBy switch
        {
            SafetyGuard.Gap => false,
            SafetyGuard.Planned => !guard.IsPlanned,
            _ => guard.Tests.Count == 0
        };

    /// <summary>Every method the repo's tests mark as a test, as <c>Class.Method</c>.</summary>
    private static HashSet<string> FindTestMethods() =>
    [
        .. TestRoots.Select(root => Path.Combine(TestPaths.RepoRoot, root))
            .SelectMany(root => Directory.EnumerateFiles(root, "*Tests.cs", SearchOption.AllDirectories))
            .Where(file => !file.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}"))
            .SelectMany(file => CSharpSyntaxTree.ParseText(File.ReadAllText(file)).GetRoot()
                .DescendantNodes().OfType<MethodDeclarationSyntax>())
            .Where(method => method.AttributeLists.SelectMany(list => list.Attributes)
                .Any(attribute => TestMarks.Contains(attribute.Name.ToString())))
            .Select(method => $"{((TypeDeclarationSyntax)method.Parent!).Identifier.Text}.{method.Identifier.Text}")
    ];
}
