using LouisAgent.Web.Docs;
using LouisAgent.Web.Framework.Content;
using LouisAgent.Web.Framework.Pages;
using Microsoft.Extensions.DependencyInjection;

namespace LouisAgent.Web.Framework.Tests.Pages;

/// <summary>
/// F164.1, step 10: How it works, at <c>/how-it-works</c>, follows one turn through every layer, then the web with the
/// backend, every identity, every pack, and the rules every turn keeps. Its identities and packs are read from the
/// disk, so a new one can't be left off the page.
/// </summary>
public class HowItWorksPageTests
{
    /// <summary>A context the framework's pages draw in: the docs' address their links read.</summary>
    private static BunitContext Context()
    {
        var ctx = new BunitContext();
        ctx.JSInterop.Mode = JSRuntimeMode.Loose;
        ctx.Services.AddSingleton(DocsAddress.GitHub("bosbevk/louis-agent", "main"));
        return ctx;
    }

    /// <summary>The folders directly under a folder of the repo, by name.</summary>
    private static IEnumerable<string> Folders(string under) =>
        Directory.GetDirectories(Path.Combine(TestPaths.RepoRoot, under)).Select(Path.GetFileName).OfType<string>();

    /// <summary>
    /// Every identity in the repo, a project named <c>LouisAgent.Identities.*</c> in a demo's <c>identity/</c> or the
    /// site's folder; its evals and judges are not identities.
    /// </summary>
    private static List<string> Identities() =>
    [
        .. new[] { "demos/louis-agent/identity", "src/site" }.SelectMany(Folders)
            .Where(name => name.StartsWith(ProjectNames.IdentityPrefix, StringComparison.Ordinal))
    ];

    /// <summary>
    /// It answers with its heading, then its five sections, each an address of its own, and the turn drawn.
    /// </summary>
    [Test]
    public void ThePage_HasItsHeading_ItsSections_AndTheTurnDrawn()
    {
        using var ctx = Context();

        var cut = ctx.Render<HowItWorksPage>();

        Assert.Multiple(() =>
        {
            Assert.That(cut.Find("h1").TextContent.Trim(), Is.EqualTo("One turn, through every layer."));
            Assert.That(cut.FindAll("section[id]").Select(section => section.Id),
                Is.EqualTo(new[] { "top", "the-web", "identities", "packs", "the-rules" }));
            Assert.That(cut.Find("section#top figure.diagram-figure svg").InnerHtml,
                Does.Contain("StreamPromptAsync"), "the turn, by the engine's own call");
            Assert.That(FrameworkContents.All.Pages.Select(entry => entry.Address), Does.Contain("/how-it-works"),
                "in the menu");
        });
    }

    /// <summary>
    /// The turn's layers are the core pipeline's, one each and in its order (CL74): the page has as many layers as
    /// <c>ChatPipeline.Build</c> has middleware, and each layer's part is found in it after the one before. So a
    /// layer added there, as the budgets were, fails here until the page names it.
    /// </summary>
    [Test]
    public void TheLayers_FollowTheTurnsPipeline()
    {
        string build = TurnsBuild();
        string[] partsInOrder =
        [
            "UseFunctionInvocation", "KeepToolsOnFinalRequestAsync", "BudgetCheckingChatClient",
            "UsageRecordingChatClient", "MarkTruncatedToolCallsAsync", "UseOpenTelemetry", "ModelReplayChatClient"
        ];

        var named = HowItWorks.Layers.InOrder.Select(layer => layer.Names[0]).ToList();
        var where = partsInOrder.Select(part => build.IndexOf(part, StringComparison.Ordinal)).ToList();

        Assert.Multiple(() =>
        {
            Assert.That(named, Is.EqualTo(new[]
            {
                "the tool loop", "the tools kept", "the budgets", "the usage", "the cut-off calls", "the trace",
                "the replay"
            }));
            Assert.That(Count(build, ".Use"), Is.EqualTo(HowItWorks.Layers.Count), "a layer for each middleware");
            Assert.That(where, Is.All.GreaterThanOrEqualTo(0), "every part is in the pipeline");
            Assert.That(where, Is.Ordered, "the parts, in the pipeline's order");
        });
    }

    /// <summary>
    /// The top band names no count of the layers (CL74), so the list under it, which the pipeline's test counts, is
    /// the one place the number lives and a new layer can't leave a stale "six" behind.
    /// </summary>
    [Test]
    public void TheTopBand_CountsNoLayers()
    {
        using var ctx = Context();

        string top = ctx.Render<HowItWorksPage>().Find("section#top").TextContent;

        string[] counts = ["four", "five", "six", "seven", "eight", "nine", "ten"];
        Assert.That(counts.Where(count => top.Contains($"{count} layers", StringComparison.Ordinal)), Is.Empty);
    }

    /// <summary>
    /// The turn's own pipeline, as written: from where <c>ChatPipeline.Build</c> starts its builder to the
    /// <c>.Build()</c> that ends it, so the summaries' client further down is never read as the turn's.
    /// </summary>
    private static string TurnsBuild()
    {
        string pipeline = File.ReadAllText(Path.Combine(TestPaths.RepoRoot,
            "src/engine/LouisAgent.Core/Agent/Turns/ChatPipeline.cs"));
        int start = pipeline.IndexOf("new ChatClientBuilder", StringComparison.Ordinal);
        int end = pipeline.IndexOf(".Build();", start, StringComparison.Ordinal);
        return pipeline[start..end];
    }

    /// <summary>How many times a piece of text is in another.</summary>
    private static int Count(string text, string piece)
    {
        int count = 0;
        for (int at = text.IndexOf(piece, StringComparison.Ordinal); at >= 0;
             at = text.IndexOf(piece, at + piece.Length, StringComparison.Ordinal))
            count++;
        return count;
    }

    /// <summary>Every identity in the repo is named on the page.</summary>
    [Test]
    public void EveryIdentity_IsNamed()
    {
        using var ctx = Context();
        var identities = Identities();

        string page = ctx.Render<HowItWorksPage>().Find("section#identities").TextContent;

        Assert.Multiple(() =>
        {
            Assert.That(identities, Has.Count.GreaterThanOrEqualTo(5));
            Assert.That(identities.Where(name => !page.Contains(name)), Is.Empty);
        });
    }

    /// <summary>Every pack in <c>packs/tools/</c> is named on the page.</summary>
    [Test]
    public void EveryPack_IsNamed()
    {
        using var ctx = Context();
        var packs = Folders("packs/tools").ToList();

        string page = ctx.Render<HowItWorksPage>().Find("section#packs").TextContent;

        Assert.Multiple(() =>
        {
            Assert.That(packs, Has.Count.GreaterThanOrEqualTo(10));
            Assert.That(packs.Where(name => !page.Contains(name)), Is.Empty);
        });
    }
}
