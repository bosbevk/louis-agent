using System.Xml.Linq;
using LouisAgent.Abstractions.Packs;
using LouisAgent.Abstractions.Tools;
using LouisAgent.Testing;
using LouisAgent.Testing.Packs;
using Microsoft.Extensions.FileProviders;

namespace LouisAgent.Packs.Rules.Tests;

/// <summary>
/// Every pack stays convertible to an MCP server (ADR 0028), held with the shared check: each tool keeps its name,
/// its input schema and its description through the MCP SDK's own wrapper, returns text, takes plain data and a
/// cancellation token when it waits, carries a safe name and names no identity, and the pack's guides are prose in
/// its own prompts. What it can't see is ADR 0028's review checklist.
/// </summary>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0028-packs-stay-convertible-to-mcp.md">ADR 0028: packs stay convertible to MCP</seealso>
public class PackConvertibilityTests
{
    /// <summary>The identity a tool may not name in the fake pack below.</summary>
    private const string FakeIdentity = "Acme";

    /// <summary>Every pack, by name.</summary>
    private static IEnumerable<string> EveryPackName() => EveryPack.All.Select(pack => pack.Name);

    /// <summary>
    /// The identities in this repository, by the short names their folders stand for, which no pack's tool may
    /// carry: each demo's under its <c>identity/</c>, and the site's under <c>src/site</c>.
    /// </summary>
    private static IReadOnlyList<string> Identities() =>
    [
        .. TestPaths.Demos().Select(demo => Path.Combine(demo, "identity")).Append(Path.Combine(TestPaths.RepoRoot,
                "src/site"))
            .Where(Directory.Exists)
            .SelectMany(Directory.EnumerateDirectories)
            .Select(Path.GetFileName).OfType<string>()
            .Where(name => name.StartsWith(ProjectNames.IdentityPrefix, StringComparison.Ordinal))
            .Select(name => ProjectNames.ShortName(name, ProjectNames.IdentityPrefix))
    ];

    /// <summary>A pack's tools come through the MCP SDK whole, and name no identity.</summary>
    [TestCaseSource(nameof(EveryPackName))]
    public void EveryPack_IsConvertibleToAnMcpServer(string name) =>
        Assert.That(PackConvertibility.Problems(EveryPack.Named(name), Identities()), Is.Empty);

    /// <summary>The identities were found, so the check above has names to refuse.</summary>
    [Test]
    public void TheIdentities_AreFound() => Assert.That(Identities(), Has.Count.GreaterThanOrEqualTo(4));

    /// <summary>
    /// Our engine and its model providers, which no pack may reference: a tool that needs a model takes Microsoft's
    /// <c>IChatClient</c> instead, so anyone can use the tool with their own model (ADR 0028, Louis's pick of three,
    /// 2026-11-23, over an interface of our own and over waiting until a tool needs one).
    /// </summary>
    private static readonly string[] EngineProjects =
        ["LouisAgent.Core", "LouisAgent.Core.Anthropic", "LouisAgent.Core.Ollama", "LouisAgent.Core.OpenAi"];

    /// <summary>Every pack's project file, by the pack's folder under <c>packs/tools</c>.</summary>
    private static IEnumerable<string> EveryPackProject() =>
        Directory.EnumerateFiles(Path.Combine(TestPaths.RepoRoot, "packs", "tools"), "*.csproj",
            SearchOption.AllDirectories).Select(Path.GetFileNameWithoutExtension).OfType<string>().Order();

    /// <summary>The references in a pack's project file that reach our engine or a model provider of ours.</summary>
    internal static IReadOnlyList<string> ModelProblems(string project, string projectFile) =>
    [
        .. XDocument.Parse(projectFile).Descendants("ProjectReference")
            .Select(reference => (string?)reference.Attribute("Include") ?? "")
            .Select(include => Path.GetFileNameWithoutExtension(include.Replace('\\', '/')))
            .Where(EngineProjects.Contains)
            .Select(name => $"{project}: references {name}; a tool that needs a model takes IChatClient")
    ];

    /// <summary>No pack reaches our engine or a provider, so its tools work with anyone's model.</summary>
    [TestCaseSource(nameof(EveryPackProject))]
    public void EveryPack_TakesItsModelFromOutside(string project)
    {
        var file = Path.Combine(TestPaths.RepoRoot, "packs", "tools", project, project + ".csproj");

        Assert.That(ModelProblems(project, File.ReadAllText(file)), Is.Empty);
    }

    /// <summary>A pack that references a provider of ours and our engine is reported with exactly those two.</summary>
    [Test]
    public void APackThatReachesOurProviders_IsReported()
    {
        const string projectFile =
            """
            <Project Sdk="Microsoft.NET.Sdk">
              <ItemGroup>
                <PackageReference Include="Microsoft.Extensions.AI.Abstractions" Version="10.0.0" />
                <ProjectReference Include="..\..\..\src\engine\LouisAgent.Abstractions\LouisAgent.Abstractions.csproj" />
                <ProjectReference Include="..\..\..\src\engine\LouisAgent.Core\LouisAgent.Core.csproj" />
                <ProjectReference Include="..\..\..\src\engine\LouisAgent.Core.Anthropic\LouisAgent.Core.Anthropic.csproj" />
              </ItemGroup>
            </Project>
            """;

        Assert.That(ModelProblems("LouisAgent.Packs.Fake", projectFile),
            Is.EqualTo(new[]
            {
                "LouisAgent.Packs.Fake: references LouisAgent.Core; a tool that needs a model takes IChatClient",
                "LouisAgent.Packs.Fake: references LouisAgent.Core.Anthropic; " +
                "a tool that needs a model takes IChatClient"
            }));
    }

    /// <summary>A pack that breaks every rule once is reported with exactly its problems.</summary>
    [Test]
    public void AnUnconvertiblePack_ListsExactlyItsProblems()
    {
        var problems = PackConvertibility.Problems(new FakeUnconvertiblePack(), [FakeIdentity]);

        Assert.That(problems, Is.EquivalentTo(new[]
        {
            "fakebad/FindForAcme: its description names the identity 'Acme'",
            "fakebad/FindForAcme: parameter 'area' names the identity 'Acme'",
            "fakebad/Count: returns Int32, not string, Task<string> or ValueTask<string>",
            "fakebad/Read: parameter 'http' is HttpClient, not plain data",
            "fakebad/Wait: waits but takes no CancellationToken",
            "fakebad/AToolNameOfSixtyFiveCharactersIsOneMoreThanAProviderAcceptsSafelyXYZ: its name isn't " +
            PackConvertibility.NameRule,
            "fakebad: skills/fakebad/SKILL.md holds a '## Skill:' procedure; " +
            "a pack's guide is prose, a procedure becomes a tool",
            "fakenoguide: skills/fakenoguide/SKILL.md isn't in the pack's prompts",
        }));
    }

    /// <summary>A pack with one toolset that hands over made tools, which it names, and the guide it gives.</summary>
    private static FakePack ReadyPack(string? skill, params string[] tools) =>
        new("ready", [new PackToolset("gate", "Made tools", skill, _ => [], _ => [], ToolNames: tools)]);

    /// <summary>A toolset of made tools needs no tool class and no guide of its own.</summary>
    [Test]
    public void AToolsetOfReadyTools_WithNoGuide_IsConvertible() =>
        Assert.That(PackConvertibility.Problems(ReadyPack(null, "gate_look", "gate_turn"), [FakeIdentity]), Is.Empty);

    /// <summary>A toolset of made tools may name a built-in guide that isn't among the pack's own prompts.</summary>
    [Test]
    public void AToolsetOfReadyTools_NamingABuiltInGuide_IsConvertible() =>
        Assert.That(PackConvertibility.Problems(ReadyPack("watching", "gate_look"), [FakeIdentity]), Is.Empty);

    /// <summary>A toolset of made tools is still asked for safe names.</summary>
    [Test]
    public void AToolsetOfReadyTools_WithAnUnsafeName_IsNot() =>
        Assert.That(PackConvertibility.Problems(ReadyPack(null, "gate_look", "gate look"), [FakeIdentity]),
            Is.EqualTo(new[] { $"gate/gate look: its name isn't {PackConvertibility.NameRule}" }));
}

/// <summary>A pack that breaks every rule once, so the list of problems is checked against a known set.</summary>
internal sealed class FakeUnconvertiblePack : IAgentPack
{
    public string Name => "fakeunconvertible";

    public IReadOnlyList<PackToolset> Toolsets { get; } =
    [
        new("fakebad", "Breaks the tool rules", Skill: "fakebad", MissingSettings: _ => [],
            CreateTools: _ => [new FakeUnconvertibleTools()], ToolTypes: [typeof(FakeUnconvertibleTools)]),
        new("fakenoguide", "Its guide isn't in its prompts", Skill: "fakenoguide",
            MissingSettings: _ => [], CreateTools: _ => [new FakeFineTools()], ToolTypes: [typeof(FakeFineTools)]),
    ];

    public IFileProvider Prompts { get; } = new FakePrompts(new Dictionary<string, string>
    {
        [PackToolset.SkillFile("fakebad")] =
            "# Fakebad\n\nA guide with a procedure.\n\n## Skill: Greet\n\n- Execution:\n\n```bash\necho hi\n```\n",
    });

    public IReadOnlyList<string> Requires => [];
}

/// <summary>Tools that each break one rule.</summary>
public sealed class FakeUnconvertibleTools
{
    /// <summary>Names an identity in its description and its parameter.</summary>
    [System.ComponentModel.Description("Finds what Acme asked for.")]
    [ToolEffect(ReadOnly = true, Idempotent = true, OpenWorld = false)]
    public string FindForAcme([System.ComponentModel.Description("The town, when Acme gave none")] string area) => area;

    /// <summary>Returns a number, not text.</summary>
    [System.ComponentModel.Description("Counts, in a number.")]
    [ToolEffect(ReadOnly = true, Idempotent = true, OpenWorld = false)]
    public int Count([System.ComponentModel.Description("What to count")] string query) => query.Length;

    /// <summary>Takes a client, not plain data.</summary>
    [System.ComponentModel.Description("Reads through a client it is handed.")]
    [ToolEffect(ReadOnly = true, Idempotent = true, OpenWorld = false)]
    public string Read([System.ComponentModel.Description("The client")] HttpClient http) => http.ToString() ?? "";

    /// <summary>Waits with no way to stop it.</summary>
    [System.ComponentModel.Description("Waits, with no way to stop it.")]
    [ToolEffect(ReadOnly = true, Idempotent = true, OpenWorld = false)]
    public Task<string> Wait([System.ComponentModel.Description("What to wait for")] string query) =>
        Task.FromResult(query);

    /// <summary>A name one character too long.</summary>
    [System.ComponentModel.Description("A name one character too long.")]
    [ToolEffect(ReadOnly = true, Idempotent = true, OpenWorld = false)]
    public string AToolNameOfSixtyFiveCharactersIsOneMoreThanAProviderAcceptsSafelyXYZ() => "";
}

/// <summary>
/// A tool as a pack's tool should be. Its description gives a web address with the identity's name in it, which is a
/// page's address and not the agent, so it is no problem.
/// </summary>
public sealed class FakeFineTools
{
    /// <summary>Finds, and can be stopped.</summary>
    [System.ComponentModel.Description("Finds, as a pack's tool should, on a page such as /acme/pages.")]
    [ToolEffect(ReadOnly = true, Idempotent = true, OpenWorld = false)]
    public Task<string> Find([System.ComponentModel.Description("What to find")] string query,
        CancellationToken cancellationToken = default) => Task.FromResult(query);
}
