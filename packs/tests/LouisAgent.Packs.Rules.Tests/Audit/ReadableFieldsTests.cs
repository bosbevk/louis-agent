using System.Reflection;
using System.Runtime.CompilerServices;
using LouisAgent.Abstractions.Packs;
using LouisAgent.Abstractions.Tools;
using LouisAgent.Abstractions.Tools.Audit;
using LouisAgent.Core.Agent.Audit;
using LouisAgent.Core.Agent.Audit.Arguments;
using LouisAgent.Core.Agent.Catalog;
using Microsoft.Extensions.FileProviders;

namespace LouisAgent.Packs.Rules.Tests.Audit;

/// <summary>
/// Every argument a pack's tools keep readable in the audit record is listed in a sorted file beside this test, one
/// line each, read from each tool's function as the engine makes it. Every other value is kept as a keyed hash.
/// </summary>
public class ReadableFieldsTests
{
    /// <summary>
    /// The fields the packs mark are the golden's lines. The update switch of the other golden files is never read
    /// here: a field kept readable is a security contract, so the file is edited by hand in the commit that marks it.
    /// </summary>
    [Test]
    public void EveryReadableField_IsInTheGolden()
    {
        string golden = Beside("ReadableFields.golden.txt");
        var pinned = File.ReadAllLines(golden).Where(line => line.Length > 0).ToList();
        var found = ReadableIn(EveryPack.All).Order(StringComparer.Ordinal).ToList();
        string kept = Path.Combine(Path.GetTempPath(), "louis-agent-audit", Path.GetFileName(golden));
        Directory.CreateDirectory(Path.GetDirectoryName(kept)!);
        File.WriteAllLines(kept, found);

        Assert.That(string.Join(Environment.NewLine, ProblemsOf(pinned, found)), Is.Empty,
            $"the list the packs keep readable changed; what this build finds is in {kept}");
    }

    /// <summary>A tool that keeps an argument readable is found, named by its pack, its tool and the field.</summary>
    [Test]
    public void AToolThatKeepsAnArgumentReadable_IsFound() =>
        Assert.That(ReadableIn([new PlantedPack()]), Does.Contain("planted: PlantedTools.Switch: branch"));

    /// <summary>A marked field inside a draft record is found by the path the audit line uses.</summary>
    [Test]
    public void AToolWhoseDraftKeepsAFieldReadable_IsFound() =>
        Assert.That(ReadableIn([new PlantedPack()]), Does.Contain("planted: PlantedTools.Propose: draft.title"));

    /// <summary>The same list in the same order has nothing to report.</summary>
    [Test]
    public void EqualLists_ReportNothing() =>
        Assert.That(ProblemsOf(["a", "b"], ["a", "b"]), Is.Empty);

    /// <summary>A line pinned twice is reported, even though every line is found.</summary>
    [Test]
    public void ADuplicatedGoldenLine_IsReported() =>
        Assert.That(string.Join("|", ProblemsOf(["a", "a", "b"], ["a", "b"])), Does.Contain("duplicated: a"));

    /// <summary>A golden that isn't sorted is reported, even though it holds the same lines.</summary>
    [Test]
    public void AGoldenOutOfOrder_IsReported() =>
        Assert.That(string.Join("|", ProblemsOf(["b", "a"], ["a", "b"])), Does.Contain("out of order"));

    /// <summary>A line only in one of the lists is reported as added or removed.</summary>
    [Test]
    public void ALineInOnlyOneList_IsReportedAsAddedOrRemoved() =>
        Assert.That(ProblemsOf(["a", "b"], ["a", "c"]), Is.EqualTo(new[] { "added: c", "removed: b" }));

    /// <summary>What is wrong between the pinned lines and the found ones, none when they are the same sorted list.</summary>
    private static List<string> ProblemsOf(IReadOnlyList<string> pinned, IReadOnlyList<string> found)
    {
        var problems = found.Except(pinned).Select(line => $"added: {line}").ToList();
        problems.AddRange(pinned.Except(found).Select(line => $"removed: {line}"));
        problems.AddRange(pinned.GroupBy(line => line).Where(group => group.Count() > 1)
            .Select(group => $"duplicated: {group.Key}"));

        // The golden is read in order, so a list that isn't sorted is a change too.
        if (!pinned.SequenceEqual(pinned.Order(StringComparer.Ordinal)))
            problems.Add("out of order: the golden is not sorted");
        return problems;
    }

    /// <summary>A file beside this test's source.</summary>
    private static string Beside(string name, [CallerFilePath] string caller = "") =>
        Path.Combine(Path.GetDirectoryName(caller)!, name);

    /// <summary>Each argument these packs' tools keep readable, as "pack: class.method: field".</summary>
    private static IEnumerable<string> ReadableIn(IEnumerable<IAgentPack> packs) =>
        from pack in packs
        from toolset in pack.Toolsets
        from type in toolset.ToolTypes ?? []
        from method in type.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly)
        from field in AuditArgumentRules.Of(AgentCatalog.FunctionOf(method, _ => null!))!.Readable
        select $"{pack.Name}: {type.Name}.{method.Name}: {field}";

    /// <summary>A made-up pack with one tool that keeps its branch readable.</summary>
    private sealed class PlantedPack : IAgentPack
    {
        /// <summary>The planted pack's name.</summary>
        public string Name => "planted";

        /// <summary>Its one toolset, the planted tools.</summary>
        public IReadOnlyList<PackToolset> Toolsets { get; } =
        [
            new("planted", "Planted tools", Skill: null, MissingSettings: _ => [],
                CreateTools: _ => [new PlantedTools()], ToolTypes: [typeof(PlantedTools)]),
        ];

        /// <summary>No prompts.</summary>
        public IFileProvider Prompts { get; } = new NullFileProvider();

        /// <summary>No other pack.</summary>
        public IReadOnlyList<string> Requires => [];
    }

    /// <summary>One tool, whose branch is marked readable.</summary>
    private sealed class PlantedTools
    {
        /// <summary>Switches to a branch.</summary>
        [ToolEffect(ReadOnly = false, Destructive = false, Idempotent = true, OpenWorld = false)]
        public string Switch([ReadableInAudit] string branch) => branch;

        /// <summary>Proposes a draft, whose title is marked readable.</summary>
        [ToolEffect(ReadOnly = false, Destructive = false, Idempotent = true, OpenWorld = false)]
        public string Propose(PlantedDraft draft) => draft.Title;
    }

    /// <summary>A small draft record with one readable field and one hashed one.</summary>
    private sealed record PlantedDraft([property: ReadableInAudit] string Title, string Body);
}
