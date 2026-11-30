using System.Reflection;
using LouisAgent.Choices;
using LouisAgent.Composition.Packs;
using LouisAgent.Composition.Tools;
using LouisAgent.Packs.Calculator;
using LouisAgent.Packs.Docs;
using LouisAgent.Packs.DotNet;
using LouisAgent.Packs.Files;
using LouisAgent.Packs.Git;
using LouisAgent.Packs.Leads;
using LouisAgent.Packs.Shell;
using LouisAgent.Packs.Site;
using LouisAgent.Packs.Triage;
using LouisAgent.Packs.Web;
using Microsoft.Extensions.FileProviders;

namespace LouisAgent.Packs.Rules.Tests;

/// <summary>
/// Every tool of every pack declares what it does to the world, so the approval policy and the MCP server read a
/// declaration, never a forgotten default. The packs move one by one: a pack still on the list may have tools that
/// declare nothing, and the list only shrinks.
/// </summary>
public class EveryToolDeclaresItsEffectTests
{
    /// <summary>
    /// The packs whose tools don't all declare their effect yet; a pack leaves when its tools do, and the list goes
    /// when it is empty.
    /// </summary>
    private static readonly HashSet<string> NotYetMoved =
    [
        CalculatorToolset.Calculator.Wire(), DocsToolset.Docs.Wire(), DotNetToolset.DotNet.Wire(),
        FilesToolset.Files.Wire(), GitToolset.Git.Wire(), LeadsToolset.Leads.Wire(), ShellPackName.Shell.Wire(),
        SiteToolset.Site.Wire(), TriageToolset.Triage.Wire(), WebToolset.Web.Wire()
    ];

    /// <summary>Every tool of a pack that has moved declares its effect.</summary>
    [Test]
    public void EveryTool_OfAMovedPack_DeclaresItsEffect() =>
        Assert.That(Undeclared(EveryPack.All.Where(pack => !NotYetMoved.Contains(pack.Name))), Is.Empty);

    /// <summary>Every name on the list is a pack, so a typo or a stale name can't keep one outside the rule.</summary>
    [Test]
    public void EveryPackNotYetMoved_IsAPack() =>
        Assert.That(NotYetMoved, Is.SubsetOf(EveryPack.All.Select(pack => pack.Name)));

    /// <summary>A pack on the list still has a tool to declare; one whose tools all declare leaves it.</summary>
    [Test]
    public void EveryPackNotYetMoved_StillHasAToolToDeclare()
    {
        var done = EveryPack.All.Where(pack => NotYetMoved.Contains(pack.Name) && !Undeclared([pack]).Any())
            .Select(pack => pack.Name);

        Assert.That(done, Is.Empty, "its tools all declare their effect: take it off the list");
    }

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
