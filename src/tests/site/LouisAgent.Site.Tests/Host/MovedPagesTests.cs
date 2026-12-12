using System.Net;
using System.Reflection;
using LouisAgent.SiteApi;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;

namespace LouisAgent.Site.Tests.Host;

/// <summary>
/// Old addresses from bookmarks and search results still lead to the pages that replaced them.
/// </summary>
public class MovedPagesTests
{
    /// <summary>The former comparison page and its sections redirect to the new page and keep the query.</summary>
    [TestCase("/csharp-ai-agent-framework")]
    [TestCase("/csharp-ai-agent-framework/ours")]
    [TestCase("/csharp-ai-agent-framework/agent-framework")]
    [TestCase("/csharp-ai-agent-framework/semantic-kernel")]
    [TestCase("/csharp-ai-agent-framework/choose")]
    public async Task TheOldComparison_RedirectsPermanentlyToTheFrameworkSite(string address)
    {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseTestServer();
        await using var app = builder.Build();
        app.MapMovedPages();
        await app.StartAsync();
        using var client = app.GetTestClient();

        using var response = await client.GetAsync($"{address}?utm_source=search");

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.MovedPermanently));
        Assert.That(response.Headers.Location?.AbsoluteUri,
            Is.EqualTo("https://framework.louis-agent.dev/comparison?utm_source=search"));
    }

    /// <summary>An old address leads to its new one, with its section and its page of a section kept.</summary>
    [TestCase("/doctors-practice-demo", "/guesthouse-demo")]
    [TestCase("/doctors-practice-demo/booking", "/guesthouse-demo/booking")]
    [TestCase("/Pricing/", "/contact")]
    public void AnOldAddress_LeadsToItsNewOne(string old, string now) =>
        Assert.That(MovedPages.Where(old), Is.EqualTo(now));

    /// <summary>An address that never moved, or only starts like one that did, stays where it is.</summary>
    [TestCase("/")]
    [TestCase("/contact")]
    [TestCase("/demos")]
    [TestCase("/proofs")]
    [TestCase("/framework/packs")]
    public void AnAddressThatNeverMoved_StaysWhereItIs(string address) =>
        Assert.That(MovedPages.Where(address), Is.Null);

    /// <summary>Every move within the site leads to a page on that site.</summary>
    [Test]
    public void EveryNewAddress_IsAPage()
    {
        var pages = typeof(App).Assembly.GetTypes()
            .SelectMany(type => type.GetCustomAttributes<RouteAttribute>()).Select(route => route.Template).ToList();

        Assert.That(MovedPages.Moves.Values, Is.SubsetOf(pages));
    }

    /// <summary>
    /// The site's host maps redirects for moved pages before it maps the site's pages.
    /// </summary>
    [Test]
    public void TheProgram_MapsTheMovedPages()
    {
        string program = File.ReadAllText(Path.Combine(TestPaths.RepoRoot,
            "src/site/LouisAgent.SiteApi/SiteApiComposition.cs"));

        Assert.That(program.IndexOf(".Pages(app => app.MapMovedPages())", StringComparison.Ordinal),
            Is.GreaterThan(0).And.LessThan(program.IndexOf(".Site<LouisAgent.Site.App>(", StringComparison.Ordinal)));
    }
}
