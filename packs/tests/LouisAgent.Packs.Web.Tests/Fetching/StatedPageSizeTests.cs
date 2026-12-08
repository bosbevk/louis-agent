using System.Net;
using LouisAgent.Core.Agent.Tools;
using LouisAgent.Core.Audit.Hashing;
using LouisAgent.Core.Config.Limits;
using LouisAgent.Core.Web.Fetching;
using Microsoft.Extensions.AI;
using static LouisAgent.Packs.Web.Tests.FakeWeb;

namespace LouisAgent.Packs.Web.Tests.Fetching;

/// <summary>
/// The page size FetchUrl tells the model is its fetcher's, the host's: with today's 5 MB the words are exactly as they
/// were, so nothing the model reads moves, and a host that sets another size has a description and an error that say
/// it.
/// </summary>
public class StatedPageSizeTests
{
    /// <summary>The description the model reads of FetchUrl, as the engine registers the tools.</summary>
    private static string FetchUrlDescription(WebTools tools)
    {
        var registry = new ToolRegistry(InMemoryAuditSink.Shared, AuditHashKey.Process, new HostLimits());
        registry.AddPublicMethods(tools);
        return registry.Live.OfType<AIFunction>().Single(tool => tool.Name == nameof(WebTools.FetchUrl)).Description;
    }

    /// <summary>The web tools over a fetcher with the page size given, on a web that answers as told.</summary>
    private static WebTools ToolsWith(long pageBytes, Func<HttpRequestMessage, HttpResponseMessage>? respond = null)
    {
        var limits = new WebLimits { PageBytes = pageBytes };
        var fetcher = new PageFetcher(limits, new StubHandler(respond ?? (_ => Html("<p>hi</p>"))), PublicDns);
        return new WebTools(new FakeSearch(), fetcher);
    }

    /// <summary>FetchUrl states the host's page size, today's in today's words.</summary>
    [TestCase(5L * 1024 * 1024, "responses over 5 MB are rejected.")]
    [TestCase(1_572_864L, "responses over 1.5 MB are rejected.")]
    public void FetchUrl_StatesTheHostsPageSize(long pageBytes, string said) =>
        Assert.That(FetchUrlDescription(ToolsWith(pageBytes)), Does.Contain(said));

    /// <summary>A page over the host's size is refused in the host's size.</summary>
    [Test]
    public async Task APageOverTheHostsSize_IsTooLarge_InThatSize()
    {
        var tools = ToolsWith(512 * 1024,
            _ => new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(new byte[600 * 1024]) });

        string result = await tools.FetchUrl("https://example.com/big");

        Assert.That(result, Does.Contain("larger than 512 KB"));
    }
}
