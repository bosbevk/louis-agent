using LouisAgent.Core.Agent.Catalog;
using LouisAgent.Core.Hosting.Builder;
using LouisAgent.Core.Prompting;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace LouisAgent.Coding.Tests;

/// <summary>What this demo loads, registered before any test reads a prompt, as a host does when it starts.</summary>
[SetUpFixture]
public class CodingPrompts
{
    /// <summary>
    /// The settings the demo's packs are read from, with values never used: nothing is called while building an
    /// engine. The departments file is read when the tools are built, so it is the demo's real one.
    /// </summary>
    private static readonly Dictionary<string, string?> Settings = new()
    {
        ["Packs:Docs:Root"] = "snapshot-docs",
        ["Packs:Triage:Runs"] = "snapshot-runs",
        ["Packs:Triage:People"] = "snapshot-people",
        ["Packs:Triage:Departments"] = Path.Combine(TestPaths.RepoRoot, "demos/louis-agent/config/departments.yaml"),
        ["Packs:Leads:To"] = "snapshot@example.test"
    };

    /// <summary>The demo's catalogue, as <c>AddCoding</c> builds it over those settings.</summary>
    public static AgentCatalog Catalog { get; } =
        new LouisAgentBuilder(new ServiceCollection(),
                new ConfigurationBuilder().AddInMemoryCollection(Settings).Build())
            .AddCoding()
            .BuildCatalog();

    /// <summary>Registers its prompts.</summary>
    [OneTimeSetUp]
    public void Register() => SkillFileSource.Use(Catalog.Prompts);
}
