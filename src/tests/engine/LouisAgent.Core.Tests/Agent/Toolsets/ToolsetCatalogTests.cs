using LouisAgent.Abstractions.Web.Search;
using LouisAgent.Core.Web;
using LouisAgent.Core.Config.Limits;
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
    /// <summary>A beta toolset marked optional.</summary>
    private const string OptionalBeta = $"{SampleToolset.Beta}?";

    /// <summary>A search provider that finds nothing.</summary>
    private sealed class NoSearch : IWebSearchProvider
    {
        /// <summary>What the tools call it.</summary>
        public string Name => "none";

        /// <summary>Finds nothing.</summary>
        public Task<IReadOnlyList<WebSearchResult>> SearchAsync(WebSearchQuery query,
            CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<WebSearchResult>>([]);
    }

    /// <summary>An instance with no peers, on which core's optional agents toolset is missing its setting.</summary>
    private static readonly ToolsetContext WithoutPeers =
        new(new AgentOptions(), new WebParts(new NoSearch(), new WebLimits()), new EngineLimits());

    /// <summary>An instance with a peer, so the agents toolset can load.</summary>
    private static readonly ToolsetContext WithPeers =
        new(new AgentOptions { AgentPeers = new Dictionary<string, Uri> { ["coder"] = new("http://coder.test/") } },
            new WebParts(new NoSearch(), new WebLimits()), new EngineLimits());

    /// <summary>The names of the toolsets these names resolve to on this instance.</summary>
    private static string[] Resolved(IEnumerable<string> names, ToolsetContext context) =>
        TestTools.Catalog.Resolve(names, context).Select(t => t.Name).ToArray();

    /// <summary>
    /// Core's catalogue is exactly its toolset enum: the shops are a pack of their own, and core names no shop.
    /// </summary>
    [Test]
    public void CoresCatalogue_IsExactlyTheCoreToolsetEnum_TheShopsAreAPack()
    {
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

    /// <summary>
    /// Only toolsets whose calls don't depend on each other's order run in parallel: reading the web and a shop pack,
    /// for which a parallel-safe definition stands in here. Files, shells, git and asking agents keep their order.
    /// </summary>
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

    /// <summary>
    /// A toolset's tool types are how its tool names are known without building it, so the objects it builds must be
    /// exactly those classes, or the catalogue advertises tools the engine never registers, or the reverse.
    /// </summary>
    [Test]
    public void EveryToolset_BuildsExactlyTheClassesItAdvertises()
    {
        // The options every toolset needs to build, as the model-request golden builds them: keys, peers, lookup agent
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
        var context = new ToolsetContext(options, new WebParts(new NoSearch(), new WebLimits()), new EngineLimits());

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

    /// <summary>An optional toolset this instance has, loads.</summary>
    [Test]
    public void AnOptionalToolsetThisInstanceHas_Loads() =>
        Assert.That(Resolved([TestToolset.Web.Wire(), $"{CoreToolset.Agents.Wire()}?"], WithPeers),
            Is.EquivalentTo(new[] { TestToolset.Web.Wire(), CoreToolset.Agents.Wire() }));

    /// <summary>An optional toolset this instance lacks is skipped.</summary>
    [Test]
    public void AnOptionalToolsetThisInstanceLacks_IsSkipped() =>
        Assert.That(Resolved([TestToolset.Web.Wire(), $"{CoreToolset.Agents.Wire()}?"], WithoutPeers),
            Is.EqualTo(new[] { TestToolset.Web.Wire() }));

    /// <summary>A required toolset this instance lacks is still refused, naming the setting it needs.</summary>
    [Test]
    public void ARequiredToolsetThisInstanceLacks_IsStillRefused() =>
        Assert.That(() => Resolved([TestToolset.Web.Wire(), CoreToolset.Agents.Wire()], WithoutPeers),
            Throws.TypeOf<ToolsetException>().With.Message.Contain("Agent:AgentPeers"));

    /// <summary>An unknown name is refused even when it is marked optional, and the valid names are listed.</summary>
    [Test]
    public void AnUnknownName_IsRefused_EvenOptional() =>
        Assert.That(() => Resolved([TestToolset.Web.Wire(), "shop?"], WithPeers),
            Throws.TypeOf<ToolsetException>().With.Message.Contain("shop").And.Message.Contain("Valid names"));

    /// <summary>
    /// Names are trimmed and kept once with their mark, and a required name wins over the same optional one.
    /// </summary>
    [TestCase(new[] { OptionalBeta, $" {OptionalBeta} " }, new[] { OptionalBeta })]
    [TestCase(new[] { OptionalBeta, SampleToolset.Beta }, new[] { SampleToolset.Beta })]
    [TestCase(new[] { SampleToolset.Alpha, OptionalBeta }, new[] { SampleToolset.Alpha, OptionalBeta })]
    public void Normalise_KeepsTheMark_AndARequiredNameWins(string[] names, string[] expected) =>
        Assert.That(ToolsetCatalog.Normalise(names), Is.EqualTo(expected));

    /// <summary>
    /// No lookup agents toolset any more: the agents toolset asks lookup agents too, and needs only its peers (a lookup
    /// agent without models is refused when it is asked). A tool still names the toolset it belongs to.
    /// </summary>
    [Test]
    public void TheLookupAgentsToolset_IsGone_TheAgentsToolsetAsksLookupAgents_AndATool_NamesItsToolset()
    {
        var agents = ToolsetCatalog.Find(CoreToolset.Agents.Wire())!;
        var without = new ToolsetContext(new AgentOptions { RatesUrl = null },
            new WebParts(new NoSearch(), new WebLimits()), new EngineLimits());
        var peered = new AgentOptions
        {
            RatesUrl = null,
            AgentPeers = new Dictionary<string, Uri> { ["coder"] = new("http://coder.test/") }
        };
        var with = new ToolsetContext(peered, new WebParts(new NoSearch(), new WebLimits()), new EngineLimits());

        Assert.That(ToolsetCatalog.All.Select(t => t.Name),
            Is.EqualTo(new[] { CoreToolset.Agents.Wire(), CoreToolset.Skills.Wire() }));
        Assert.That(agents.MissingSettings(without), Is.EqualTo(new[] { "Agent:AgentPeers" }));
        Assert.That(agents.IsAvailable(with), Is.True);
        Assert.That(agents.Skill, Is.EqualTo(CoreToolset.Agents.Wire()));
        Assert.That(TestTools.Catalog.ToolsetOf("FetchUrl"), Is.EqualTo(TestToolset.Web.Wire()));
        Assert.That(TestTools.Catalog.ToolsetOf("ReadWorkspaceFile"), Is.EqualTo(TestToolset.Files.Wire()));
        Assert.That(AgentCatalog.CoreOnly.ToolsetOf("CreateSkill"), Is.Null, "engine-provided: no toolset builds it");
    }

    /// <summary>An optional toolset's name is the name without its mark.</summary>
    [TestCase(OptionalBeta, SampleToolset.Beta)]
    [TestCase(SampleToolset.Alpha, SampleToolset.Alpha)]
    public void TheNameOfAnOptionalToolset_IsWithoutItsMark(string name, string expected) =>
        Assert.That(ToolsetCatalog.NameOf(name), Is.EqualTo(expected));
}
