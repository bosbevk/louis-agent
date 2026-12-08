using System.Reflection;
using LouisAgent.Abstractions.Packs;
using LouisAgent.Abstractions.Tools;
using LouisAgent.Abstractions.Tools.Audit;
using LouisAgent.Core.Agent.Audit;
using LouisAgent.Core.Agent.Audit.Arguments;
using LouisAgent.Core.Agent.Catalog;
using Microsoft.Extensions.FileProviders;

namespace LouisAgent.Packs.Rules.Tests.Audit;

/// <summary>
/// No pack keeps any of its tools' arguments readable in the audit record yet: every value is kept as a keyed hash,
/// read from each tool's function as the engine makes it.
/// </summary>
public class ReadableFieldsTests
{
    /// <summary>No tool of any pack keeps an argument readable.</summary>
    [Test]
    public void NoPackTool_KeepsAnArgumentReadable() => Assert.That(ReadableIn(EveryPack.All), Is.Empty);

    /// <summary>A tool that keeps an argument readable is found, named by its pack, its tool and the field.</summary>
    [Test]
    public void AToolThatKeepsAnArgumentReadable_IsFound() =>
        Assert.That(ReadableIn([new PlantedPack()]), Is.EqualTo(new[] { "planted: PlantedTools.Switch: branch" }));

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
    }
}
