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
        "AP3", "AP4", "AP5", "AP6", "AP7", "AP8", "AP9", "WS2", "WS4", "PR1", "PR2", "PR3", "PR5", "NW2", "NW3",
        "NW4", "HK3", "HK4", "HK6", "HK7"
    ];

    /// <summary>The attributes that make a method a test NUnit runs.</summary>
    private static readonly HashSet<string> TestMarks = ["Test", "TestCase", "TestCaseSource"];

    /// <summary>The folders that hold the repo's tests: the framework's, the packs' and each demo's.</summary>
    private static readonly string[] TestRoots = ["src/tests", "packs/tests", "demos"];

    /// <summary>A section's two letters and a number: <c>AP1</c>, <c>HK12</c>, never <c>A1</c> or <c>ap1</c>.</summary>
    [GeneratedRegex("^[A-Z]{2}[0-9]+$")]
    private static partial Regex IdShape();

    [Test]
    public void EveryGuard_HasItsOwnId()
    {
        var guards = SafetyGuard.Read(File.ReadAllText(SafetyGuard.PagePath));

        var withoutId = guards.Where(guard => !IdShape().IsMatch(guard.Id)).Select(guard => guard.Feature);
        var repeated = guards.GroupBy(guard => guard.Id).Where(ids => ids.Count() > 1).Select(ids => ids.Key);

        Assert.Multiple(() =>
        {
            Assert.That(guards, Is.Not.Empty, "the safety page has no tables");
            Assert.That(withoutId, Is.Empty, "a guard has no id, such as AP1, in its table's Id column");
            Assert.That(repeated, Is.Empty, "two guards share an id");
        });
    }

    [Test]
    public void EveryGuard_NamesTheTestThatHoldsIt_OrIsAKnownGap()
    {
        var guards = SafetyGuard.Read(File.ReadAllText(SafetyGuard.PagePath));
        var tests = TestMethods();

        var unread = guards.Where(Unread).Select(guard => $"{guard.Id}: '{guard.HeldBy}'");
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

    [TestCase("| Id | Feature | Status | Held by |\n|---|---|---|---|\n| AP1 | A | Built | `T.M` |", "AP1", "`T.M`")]
    [TestCase("| Feature | Status |\n|---|---|\n| A | Built |", "", "")]
    public void AGuard_IsReadByItsColumnsNames(string page, string id, string heldBy)
    {
        var guard = SafetyGuard.Read(page).Single();

        Assert.That((guard.Id, guard.HeldBy), Is.EqualTo((id, heldBy)));
    }

    /// <summary>A cell that is no test, no gap and no planned mark, or says planned of a built guard.</summary>
    private static bool Unread(SafetyGuard guard) =>
        guard.HeldBy switch
        {
            SafetyGuard.Gap => false,
            SafetyGuard.Planned => !guard.IsPlanned,
            _ => guard.Tests.Count == 0
        };

    /// <summary>Every method the repo's tests mark as a test, as <c>Class.Method</c>.</summary>
    private static HashSet<string> TestMethods() =>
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
