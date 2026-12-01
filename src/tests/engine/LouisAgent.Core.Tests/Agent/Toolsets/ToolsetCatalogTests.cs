using LouisAgent.Core.Web;
using LouisAgent.Core.Config.Limits;
using LouisAgent.Composition.Web.Search;
using LouisAgent.Choices;
using LouisAgent.Core.Agent.Toolsets;
using LouisAgent.Core.Agent.Catalog;
using LouisAgent.Core.Config;

namespace LouisAgent.Core.Tests.Agent.Toolsets;

/// <summary>
/// The toolsets a session can load. A name ending in <c>?</c> is optional: it loads when this instance has the toolset
/// and is skipped when it doesn't, so an agent still works on a deployment without that toolset's settings. An unknown
/// name stays an error, <c>?</c> or not: a typo is never skipped in silence.
/// </summary>
public class ToolsetCatalogTests
{
    [Test]
    public void CoresCatalogue_IsExactlyTheCoreToolsetEnum_TheShopsAreAPack()
    {
        // The shops became packs of their own, which went with Puls to its own repository; core names no shop. The
        // enum is core's whole list (ADR 0043).
        Assert.That(ToolsetCatalog.All.Select(t => t.Name),
            Is.EquivalentTo(Enum.GetValues<CoreToolset>().Select(t => t.Wire())));
        Assert.That(AgentCatalog.CoreOnly.ToolNames, Has.None.EqualTo("FindProducts"));
    }

    /// <summary>
    /// A toolset keeps loaded the tools its built-in skill names, read from the skill's header; one whose skill
    /// names none, or that has no skill, keeps none.
    /// </summary>
    [Test]
    public void AToolset_KeepsLoaded_TheToolsItsSkillNames()
    {
        ToolsetDefinition Toolset(TestToolset name) =>
            ToolsetDefinition.Of(TestTools.Pack.Toolsets.Single(t => t.Name == name.Wire()));

        Assert.Multiple(() =>
        {
            Assert.That(Toolset(TestToolset.Git).Loaded, Is.EqualTo(new[] { "GetStatus" }));
            Assert.That(Toolset(TestToolset.Files).Loaded, Is.Empty);
        });
    }

    // Only toolsets whose calls don't depend on each other's order run in parallel: reading the web and the shops (a
    // pack, so a parallel-safe definition stands in for it here). Files, shells, git and asking agents keep their
    // order.
    [Test]
    public void OnlyTheWebAndTheShops_RunInParallel()
    {
        var shops = new ToolsetDefinition(SampleToolset.Beta, "a pack's", Skill: null, MissingSettings: _ => [],
            CreateTools: _ => [], ParallelSafe: true);
        Assert.That(ToolsetCatalog.All.Where(t => t.ParallelSafe), Is.Empty, "core's own hand work on");
        Assert.That(
            ToolsetCatalog.RunsInParallel([
                TestTools.Catalog.Toolsets.Single(t => t.Name == TestToolset.Web.Wire()), shops
            ]), Is.True,
            "the cook");
        Assert.That(
            ToolsetCatalog.RunsInParallel([
                ToolsetCatalog.Find(CoreToolset.Agents.Wire())!,
                TestTools.Catalog.Toolsets.Single(t => t.Name == TestToolset.Web.Wire())
            ]), Is.False, "Puls");
        Assert.That(
            ToolsetCatalog.RunsInParallel([
                ToolsetCatalog.Find(CoreToolset.Skills.Wire())!,
                TestTools.Catalog.Toolsets.Single(t => t.Name == TestToolset.Web.Wire())
            ]), Is.False);
        Assert.That(ToolsetCatalog.RunsInParallel([]), Is.False, "no toolsets: the coding agent's default tools");
    }

    // A toolset's ToolTypes is how its tool names are known without building it, so the objects CreateTools
    // builds must be exactly those classes, or the catalogue advertises tools the engine never registers (or the
    // reverse).
    [Test]
    public void EveryToolset_BuildsExactlyTheClassesItAdvertises()
    {
        // The options every toolset needs to build (as the model-request golden builds them): keys, peers, lookup agent
        // models, a browser.
        var options = new AgentOptions
        {
            WorkspaceRoot = Path.GetTempPath(),
            SkillsDirectory = Path.GetTempPath(),
            RatesUrl = null,
            AgentPeers = new Dictionary<string, Uri> { ["coder"] = new("http://coder.test/") },
            LookupLlms = new Dictionary<string, IReadOnlyList<string>> { ["*"] = ["instance"] },
            BrowserUrl = "http://browser.test:9222"
        };
        var context = new ToolsetContext(options, new WebParts(new NoSearch()), new EngineLimits());

        Assert.Multiple(() =>
        {
            foreach (var toolset in ToolsetCatalog.All.Where(t => !t.IsEngineProvided))
            {
                var built = toolset.CreateTools!(context).Select(o => o.GetType()).ToList();
                Assert.That(built, Is.EquivalentTo(toolset.ToolTypes ?? []),
                    $"{toolset.Name}: CreateTools and ToolTypes disagree");
            }
        });
    }

    private sealed class NoSearch : IWebSearchProvider
    {
        public string Name => "none";

        public Task<IReadOnlyList<WebSearchResult>> SearchAsync(WebSearchQuery query,
            CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<WebSearchResult>>([]);
    }

    // The shops are a pack, so core's own optional toolset here is agents, which needs a peer the same way.
    private static readonly ToolsetContext WithoutPeers =
        new(new AgentOptions(), new WebParts(new NoSearch()), new EngineLimits());

    private static readonly ToolsetContext WithPeers =
        new(new AgentOptions { AgentPeers = new Dictionary<string, Uri> { ["coder"] = new("http://coder.test/") } },
            new WebParts(new NoSearch()), new EngineLimits());

    private static string[] Resolved(IEnumerable<string> names, ToolsetContext context) =>
        TestTools.Catalog.Resolve(names, context).Select(t => t.Name).ToArray();

    [Test]
    public void AnOptionalToolsetThisInstanceHas_Loads() =>
        Assert.That(Resolved([TestToolset.Web.Wire(), CoreToolset.Agents.Wire() + "?"], WithPeers),
            Is.EquivalentTo(new[] { TestToolset.Web.Wire(), CoreToolset.Agents.Wire() }));

    [Test]
    public void AnOptionalToolsetThisInstanceLacks_IsSkipped() =>
        Assert.That(Resolved([TestToolset.Web.Wire(), CoreToolset.Agents.Wire() + "?"], WithoutPeers),
            Is.EqualTo(new[] { TestToolset.Web.Wire() }));

    [Test]
    public void ARequiredToolsetThisInstanceLacks_IsStillRefused() =>
        Assert.That(() => Resolved([TestToolset.Web.Wire(), CoreToolset.Agents.Wire()], WithoutPeers),
            Throws.TypeOf<ToolsetException>().With.Message.Contain("Agent:AgentPeers"));

    [Test]
    public void AnUnknownName_IsRefused_EvenOptional() =>
        Assert.That(() => Resolved([TestToolset.Web.Wire(), "shop?"], WithPeers),
            Throws.TypeOf<ToolsetException>().With.Message.Contain("shop").And.Message.Contain("Valid names"));

    [TestCase(new[] { SampleToolset.Beta + "?", " " + SampleToolset.Beta + "? " }, new[] { SampleToolset.Beta + "?" })]
    [TestCase(new[] { SampleToolset.Beta + "?", SampleToolset.Beta }, new[] { SampleToolset.Beta })]
    [TestCase(new[] { SampleToolset.Alpha, SampleToolset.Beta + "?" },
        new[] { SampleToolset.Alpha, SampleToolset.Beta + "?" })]
    public void Normalise_KeepsTheMark_AndARequiredNameWins(string[] names, string[] expected) =>
        Assert.That(ToolsetCatalog.Normalise(names), Is.EqualTo(expected));

    [TestCase(SampleToolset.Beta + "?", SampleToolset.Beta)]
    [TestCase(SampleToolset.Alpha, SampleToolset.Alpha)]
    public void TheNameOfAnOptionalToolset_IsWithoutItsMark(string name, string expected) =>
        Assert.That(ToolsetCatalog.NameOf(name), Is.EqualTo(expected));
}
