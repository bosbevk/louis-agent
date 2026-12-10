using System.Reflection;
using LouisAgent.Api.Site.Rendering;
using LouisAgent.SiteFrameworkApi;
using LouisAgent.Web.Components.Areas;
using LouisAgent.Web.Docs.Contents;
using LouisAgent.Web.Evals.Public.Pages;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.FileProviders;

namespace LouisAgent.SiteFramework.Tests.Pages;

/// <summary>
/// The framework's site shows its Orbi's published run in public: the Evals page and a conversation's own page are
/// the framework's public eval pages, which the site's areas bring, and a crawler gets the run in the page.
/// </summary>
public class PublicEvalsTests
{
    /// <summary>The site's own files, which the host hands a page as its web root.</summary>
    private static readonly string WebRoot =
        Path.Combine(TestPaths.RepoRoot, "src/site/LouisAgent.SiteFramework/wwwroot");

    /// <summary>Every page on the site's router, with its route.</summary>
    private static List<(Type Page, string Template)> Routes() =>
        new ServiceCollection().AddSiteAreas(FrameworkAreas.Name).BuildServiceProvider()
            .GetRequiredService<SiteAreas>().PageAssemblies
            .SelectMany(assembly => assembly.GetTypes())
            .SelectMany(type => type.GetCustomAttributes<RouteAttribute>().Select(route => (type, route.Template)))
            .ToList();

    /// <summary>The router has the Evals page and a conversation's own page.</summary>
    [Test]
    public void TheEvalsPages_AreTheFrameworksPublicOnes()
    {
        var routes = Routes();

        Assert.Multiple(() =>
        {
            Assert.That(routes, Does.Contain((typeof(PublicEvalsPage), "/evals")));
            Assert.That(routes, Does.Contain((typeof(PublicConversationPage), "/evals/run/{Conversation}")));
        });
    }

    /// <summary>
    /// The menu lists Evals right after Cost and evals, so the page turn at the foot of that page leads to the run.
    /// </summary>
    [Test]
    public void TheMenu_ListsEvals_AfterCostAndEvals()
    {
        using var site = new ServiceCollection().AddSiteAreas(FrameworkAreas.Name).BuildServiceProvider();

        var next = site.GetRequiredService<DocsContents>().FindAfter("/cost-and-evals");

        Assert.That(next, Is.EqualTo(new DocsEntry("Evals", "/evals")));
    }

    /// <summary>The Evals page is titled by its menu name, as every page of the site is, then the site's.</summary>
    [Test]
    public async Task TheEvalsPage_IsTitledByItsMenuName()
    {
        var prerenderer = new PagePrerenderer(FrameworkPageServices.Register, new PhysicalFileProvider(WebRoot));

        var rendered = await prerenderer.RenderAsync(typeof(PublicEvalsPage),
            new Uri("https://framework.louis-agent.dev/evals"));

        Assert.That(rendered?.Title, Is.EqualTo("Evals · louis-agent"));
    }

    /// <summary>
    /// The Evals page reaches a crawler with the framework Orbi's published run: its conversations, each linking to
    /// its own public page.
    /// </summary>
    [Test]
    public async Task TheEvalsPage_HasTheFrameworkOrbisRun()
    {
        var prerenderer = new PagePrerenderer(FrameworkPageServices.Register, new PhysicalFileProvider(WebRoot));

        var rendered = await prerenderer.RenderAsync(typeof(PublicEvalsPage),
            new Uri("https://framework.louis-agent.dev/evals"));

        Assert.That(rendered?.Body ?? "", Does.Contain("href=\"/evals/run/framework-from-the-docs\""));
    }
}
