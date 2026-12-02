using System.Reflection;
using LouisAgent.Site.Admin;
using LouisAgent.Web.Budgets.Admin;
using LouisAgent.Web.Evals.Admin;
using LouisAgent.Web.Components.Admin.Overview;
using LouisAgent.Web.Components.Areas;
using LouisAgent.Web.Components.Areas.Overview;
using LouisAgent.Web.Pages.Admin;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace LouisAgent.Site.Tests.Admin;

/// <summary>
/// F127.8, Louis: louis-agent.dev's admin, behind the admin key for now; his pick of three designs, the overview first.
/// The site names its admin through its areas (ADR 0120), counting the guide's leads, and the framework's admin pages,
/// the overview among them, are its router's.
/// </summary>
public class SiteAdminTests
{
    /// <summary>The site's areas, as its program names them.</summary>
    private static ServiceProvider Areas() =>
        new ServiceCollection().AddSiteAreas(LouisAgentDevAreas.Name).BuildServiceProvider();

    /// <summary>The overview counts the guide's leads, by the tool that sends one.</summary>
    [Test]
    public void TheAdmin_CountsTheGuidesLeads() =>
        Assert.That(Areas().GetRequiredService<OverviewCounts>().Tools,
            Is.EqualTo(new[] { new CountedTool("SendLead", "leads") }));

    /// <summary>
    /// F144, F142, F126.3.2, F7.1: the site's admin plugs in the overview, its own Resume area, the evals' pages and
    /// the budgets'. Its packs offer no screen, so its home draws the overview's card, the CV's, the evals' and the
    /// budgets', and nothing else.
    /// </summary>
    [Test]
    public void TheAdminsHome_IsTheOverviewsCard_TheResumes_TheEvals_ThenTheBudgets()
    {
        var areas = Areas().GetRequiredService<SiteAreas>();

        Assert.Multiple(() =>
        {
            Assert.That(areas.AdminCards,
                Is.EqualTo(new[] { typeof(OverviewCard), typeof(ResumeCard), typeof(EvalsCard), typeof(BudgetsCard) }));
            Assert.That(areas.PageAssemblies.SelectMany(page => page.GetTypes())
                    .SelectMany(type => type.GetCustomAttributes<RouteAttribute>()).Select(route => route.Template),
                Does.Contain("/admin").And.Contain("/admin/evals").And.Contain("/admin/budgets"),
                "the home opens, and the evals' and the budgets' pages");
        });
    }

    /// <summary>
    /// F142, F126.3.2, F7.1: the sidebar has the Resume area's link under the overview's, leading to the editor, then
    /// the evals' link, then the budgets'.
    /// </summary>
    [Test]
    public void TheSidebar_HasTheResume_UnderTheOverview_ThenTheEvals_ThenTheBudgets()
    {
        var areas = Areas().GetRequiredService<SiteAreas>();
        using var ctx = new BunitContext();

        var link = ctx.Render<ResumeLinks>().Find("a.side-link");

        Assert.Multiple(() =>
        {
            Assert.That(areas.AdminLinks,
                Is.EqualTo(new[]
                {
                    typeof(OverviewLinks), typeof(ResumeLinks), typeof(EvalsLinks), typeof(BudgetsLinks)
                }));
            Assert.That(link.GetAttribute("href"), Is.EqualTo("admin/resume"));
            Assert.That(link.TextContent.Trim(), Is.EqualTo("Resume"));
        });
    }

    /// <summary>The router has the framework's admin pages, so /admin/overview opens.</summary>
    [Test]
    public void TheRouter_HasTheOverview()
    {
        var pages = Areas().GetRequiredService<SiteAreas>().PageAssemblies;

        Assert.That(pages.SelectMany(page => page.GetTypes())
                .SelectMany(type => type.GetCustomAttributes<RouteAttribute>()).Select(route => route.Template),
            Does.Contain("/admin/overview"));
    }

    /// <summary>
    /// The site's router takes the pages its areas bring, as every site's does (F127.6), so /admin/overview opens
    /// rather than the site's not-found page (Louis, opening it on the PC).
    /// </summary>
    [Test]
    public void TheRouter_TakesTheAreasPages() =>
        Assert.That(File.ReadAllText(Path.Combine(TestPaths.RepoRoot, "src/site/LouisAgent.Site/App.razor")),
            Does.Contain("AdditionalAssemblies=\"Areas.PageAssemblies\""));

    /// <summary>
    /// No route is the site's and an area's both: the router refuses two pages on one route, and the whole site fails
    /// (Louis's /admin/overview: the site's own catch-all and the framework's, once the admin brought its pages).
    /// </summary>
    [Test]
    public void NoRoute_IsTwice()
    {
        var assemblies = Areas().GetRequiredService<SiteAreas>().PageAssemblies.Append(typeof(App).Assembly).Distinct();
        var routes = assemblies.SelectMany(assembly => assembly.GetTypes())
            .SelectMany(type => type.GetCustomAttributes<RouteAttribute>().Select(route => route.Template));

        Assert.That(routes.GroupBy(route => route).Where(same => same.Count() > 1).Select(same => same.Key),
            Is.Empty);
    }

    /// <summary>
    /// The site's settings name the admin's own key, a secret left empty, which falls back to the API's.
    /// </summary>
    [Test]
    public void TheSettings_NameTheAdminsKey()
    {
        var settings = new ConfigurationBuilder()
            .AddJsonFile(Path.Combine(TestPaths.RepoRoot, "src/site/LouisAgent.SiteApi/appsettings.json"))
            .Build();

        Assert.That(settings.GetSection("Api:Admin:Key") is { Value: "" } key && key.Exists(), Is.True);
    }

    /// <summary>The overview page is the framework's, never the site's own copy.</summary>
    [Test]
    public void TheOverview_IsTheFrameworks() =>
        Assert.That(typeof(Overview).Assembly.GetName().Name, Is.EqualTo("LouisAgent.Web"));
}
