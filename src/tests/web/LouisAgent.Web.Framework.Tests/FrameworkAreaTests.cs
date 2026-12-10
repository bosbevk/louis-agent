using LouisAgent.Web.Components.Areas;
using LouisAgent.Web.Docs.Contents;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;

namespace LouisAgent.Web.Framework.Tests;

/// <summary>
/// The framework's pages are a package a site turns on with <c>.Framework()</c>, as it turns on the accounts: one
/// area, which brings its pages to the site's router and their contents to its menu.
/// </summary>
public class FrameworkAreaTests
{
    /// <summary>Named, the framework is one area, and its pages join the site's router.</summary>
    [Test]
    public void TheFramework_IsAnArea_WithItsPages()
    {
        var services = new ServiceCollection();

        services.AddSiteAreas(areas => areas.Framework());

        var areas = (SiteAreas)services.Single(d => d.ServiceType == typeof(SiteAreas)).ImplementationInstance!;
        Assert.Multiple(() =>
        {
            Assert.That(areas.Names, Is.EqualTo(new[] { "framework" }));
            Assert.That(areas.PageAssemblies, Does.Contain(FrameworkLibrary.Assembly));
        });
    }

    /// <summary>
    /// The framework's pages bring their own contents, in reading order, for the docs layout's menu and page turns:
    /// every page in it is a page of the package, so the menu never leads nowhere.
    /// </summary>
    [Test]
    public void TheFramework_BringsItsContents_EachAPageOfIt()
    {
        var services = new ServiceCollection();
        services.AddSiteAreas(areas => areas.Framework());

        var contents = services.BuildServiceProvider().GetRequiredService<DocsContents>();
        var routes = FrameworkLibrary.Assembly.GetTypes()
            .SelectMany(type => type.GetCustomAttributes(typeof(RouteAttribute), false).Cast<RouteAttribute>())
            .Select(route => route.Template).ToList();

        Assert.Multiple(() =>
        {
            Assert.That(contents.Groups.SelectMany(group => group.Entries).Select(entry => entry.Address),
                Is.SubsetOf(routes));
            Assert.That(contents.FindEntry("/")?.Title, Is.EqualTo("Overview"));
        });
    }

    /// <summary>
    /// A site that grows the framework's contents gets them grown in the menu: its own page among the framework's,
    /// none of theirs lost.
    /// </summary>
    [Test]
    public void ASitesOwnPage_JoinsTheFrameworksContents()
    {
        var evals = new DocsEntry("Evals", "/evals");
        var services = new ServiceCollection();
        services.AddSiteAreas(areas => areas.Framework(contents => contents.InsertAfter("/cost-and-evals", evals)));

        var contents = services.BuildServiceProvider().GetRequiredService<DocsContents>();

        Assert.Multiple(() =>
        {
            Assert.That(contents.FindAfter("/cost-and-evals"), Is.EqualTo(evals));
            Assert.That(contents.Pages, Has.Count.EqualTo(FrameworkContents.All.Pages.Count + 1));
        });
    }
}
