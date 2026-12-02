using LouisAgent.Abstractions.Web.Search;
using LouisAgent.Core.Config.Limits;
using LouisAgent.Core.Agent.Toolsets;
using LouisAgent.Core.Config;
using LouisAgent.Core.Config.Choices;
using LouisAgent.Core.Sessions.Replay;
using LouisAgent.Core.Web;
using LouisAgent.Core.Web.Abstractions.Fetching;
using LouisAgent.Core.Web.Abstractions.Rendering;
using LouisAgent.Core.Web.Abstractions.Search;

namespace LouisAgent.Core.Tests.Agent.Toolsets;

/// <summary>A pack can tell an eval's trial from a real chat: only recording or replaying the web counts.</summary>
public class ToolsetContextTrialTests
{
    /// <summary>A session's context on a web whose search is never asked.</summary>
    private static ToolsetContext Context() =>
        new(new AgentOptions(), new WebParts(new TrialNoSearch(), new WebLimits()), new EngineLimits());

    /// <summary>What counts as a trial, by how the session's web is set.</summary>
    [TestCase(WebReplayMode.Record, true)]
    [TestCase(WebReplayMode.Replay, true)]
    [TestCase(WebReplayMode.Off, false)]
    public void ATrial_IsAWebThatIsRecordedOrReplayed(WebReplayMode web, bool expected)
    {
        using var _ = SessionReplay.Use(new SessionReplay(web, "trial-1", false));

        Assert.That(Context().InATrial, Is.EqualTo(expected));
    }

    /// <summary>A real chat has none of it.</summary>
    [Test]
    public void ARealChat_IsNoTrial() => Assert.That(Context().InATrial, Is.False);

    /// <summary>A search provider these tests never ask.</summary>
    private sealed class TrialNoSearch : IWebSearchProvider
    {
        /// <inheritdoc />
        public string Name => "None";

        /// <inheritdoc />
        public Task<IReadOnlyList<WebSearchResult>> SearchAsync(WebSearchQuery query,
            CancellationToken cancellationToken = default) => Task.FromResult<IReadOnlyList<WebSearchResult>>([]);
    }
}

/// <summary>
/// The context reads the web through the seam: what the parts given say, and the "not set up" answers for what a host
/// gave none of, so a tool says why instead of failing on a null.
/// </summary>
public class ToolsetContextWebTests
{
    /// <summary>A search provider that finds nothing.</summary>
    private sealed class NoSearch : IWebSearchProvider
    {
        /// <summary>What the tools call it.</summary>
        public string Name => "none";

        /// <summary>Finds nothing.</summary>
        public Task<IReadOnlyList<WebSearchResult>> SearchAsync(WebSearchQuery query,
            CancellationToken cancellationToken = default) => Task.FromResult<IReadOnlyList<WebSearchResult>>([]);
    }

    /// <summary>The search given is the tools' search, and with no browser given there is none.</summary>
    [Test]
    public void ThePartsGiven_AreWhatTheToolsGet()
    {
        var search = new NoSearch();

        var context = new ToolsetContext(new AgentOptions(), new WebParts(search, new WebLimits()), new EngineLimits());

        Assert.Multiple(() =>
        {
            Assert.That(context.WebSearch, Is.SameAs(search));
            Assert.That(context.Browser, Is.Null);
        });
    }

    /// <summary>The setup is what the parts say, and none without a web library.</summary>
    [Test]
    public void TheSetup_IsWhatThePartsSay_AndNoneWithoutAWebLibrary()
    {
        var named = new WebSetup("none", false, null, false);
        var limits = new EngineLimits();

        var none = new ToolsetContext(new AgentOptions(), new NoWebAccess(limits.Web), limits).Web.Setup;
        var given = new ToolsetContext(new AgentOptions(), new WebParts(new NoSearch(), limits.Web, Setup: named),
            limits).Web.Setup;

        Assert.That((none, given), Is.EqualTo((WebSetup.None, named)));
    }

    /// <summary>
    /// Without a web library every part says web access isn't set up: no browser, and a search, a renderer and a
    /// fetcher that each fail with why.
    /// </summary>
    [Test]
    public void WithoutAWebLibrary_EveryPartSaysItIsNotSetUp()
    {
        var context = new ToolsetContext(new AgentOptions(), new NoWebAccess(new WebLimits()), new EngineLimits());

        Assert.Multiple(() =>
        {
            Assert.That(context.Browser, Is.Null);
            Assert.ThrowsAsync<WebSearchException>(() => context.WebSearch.SearchAsync(new WebSearchQuery("x", 1)));
            Assert.ThrowsAsync<PageRenderException>(() =>
                context.Renderer.RenderAsync(new Uri("https://example.test/")));
            Assert.ThrowsAsync<BlockedAddressException>(() =>
                context.NewFetcher().EnsurePublicAsync(new Uri("https://example.test/")));
        });
    }
}
