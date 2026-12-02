using System.Reflection;
using LouisAgent.Abstractions.Packs;
using LouisAgent.Abstractions.Tools;
using Microsoft.Extensions.FileProviders;

namespace LouisAgent.Packs.Rules.Tests;

/// <summary>
/// Every tool of every pack declares what it does to the world, so the approval policy and the MCP server read a
/// declaration, never a forgotten default.
/// </summary>
public class EveryToolDeclaresItsEffectTests
{
    /// <summary>Every tool of every pack declares its effect.</summary>
    [Test]
    public void EveryTool_OfEveryPack_DeclaresItsEffect() => Assert.That(Undeclared(EveryPack.All), Is.Empty);

    /// <summary>A tool that declares nothing is found, named by its pack, its class and its method.</summary>
    [Test]
    public void AToolThatDeclaresNothing_IsFound() =>
        Assert.That(Undeclared([new PlantedPack()]), Is.EqualTo(new[] { "planted: PlantedTools.Forgotten" }));

    /// <summary>
    /// Each tool of these packs that declares no effect, as "pack: class.method": a tool is a public instance method a
    /// toolset's class declares, the rule the engine registers tools by.
    /// </summary>
    private static IEnumerable<string> Undeclared(IEnumerable<IAgentPack> packs) =>
        from pack in packs
        from toolset in pack.Toolsets
        from type in toolset.ToolTypes ?? []
        from method in type.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly)
        where !method.IsDefined(typeof(ToolEffectAttribute), inherit: true)
        select $"{pack.Name}: {type.Name}.{method.Name}";

    /// <summary>A made-up pack with one tool that declares its effect and one that forgot.</summary>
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

    /// <summary>Two tools: one declares a read, one declares nothing.</summary>
    private sealed class PlantedTools
    {
        /// <summary>A read that says so.</summary>
        [ToolEffect(ReadOnly = true, OpenWorld = false)]
        public string Declared() => "";

        /// <summary>A tool that forgot to declare.</summary>
        public string Forgotten() => "";
    }
}
