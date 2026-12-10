using System.Net;
using LouisAgent.Api.Contracts.Site;
using LouisAgent.Web.Components.Areas;
using LouisAgent.Web.Evals.Client.Addresses;
using LouisAgent.Web.Evals.Public.Runs;
using LouisAgent.Web.Evals.Public.Tests.Runs;
using Microsoft.Extensions.DependencyInjection;

namespace LouisAgent.Web.Evals.Public.Tests;

/// <summary>
/// The public eval pages are an area a site names with <c>.PublicEvals(eval)</c>: their own pages, the reader of the
/// run that site publishes, and the public addresses. It needs no admin, brings none of the admin's pages, and a site
/// that names it not ships none.
/// </summary>
public class PublicEvalsAreaTests
{
    /// <summary>The admin's layout a site gives its admin pages.</summary>
    private sealed class AdminLayout;

    /// <summary>
    /// Named with the guide's eval, the area registers its pages, the guide run's reader and its links; given none of
    /// the site's files, as in the browser, the reader asks the site's own address.
    /// </summary>
    [Test]
    public async Task ThePublicEvals_AreAnArea_WithTheirPagesReaderAndAddresses()
    {
        var stub = new StubHandler(_ => new HttpResponseMessage(HttpStatusCode.NotFound));
        var services = new ServiceCollection();
        services.AddScoped(_ => new HttpClient(stub) { BaseAddress = new Uri("http://localhost/") });

        services.AddSiteAreas(areas => areas.PublicEvals("guide"));

        using var provider = services.BuildServiceProvider();
        using var scope = provider.CreateScope();
        await scope.ServiceProvider.GetRequiredService<PublishedRun>().FindRunAsync();
        Assert.Multiple(() =>
        {
            Assert.That(AreasOf(services).Names, Does.Contain("public-evals"));
            Assert.That(AreasOf(services).PageAssemblies, Does.Contain(PublicEvalsLibrary.Assembly));
            Assert.That(stub.Requests.Single().Url, Is.EqualTo("http://localhost/evals/guide.json"));
            Assert.That(scope.ServiceProvider.GetRequiredService<PublicRunAddresses>(),
                Is.InstanceOf<IRunAddresses>());
        });
    }

    /// <summary>
    /// Where the framework gives the site's own files, as the server's prerender does, the run is read through them
    /// and the site's address is never asked.
    /// </summary>
    [Test]
    public async Task WithTheSitesFilesGiven_TheRunIsReadThroughThem()
    {
        var stub = new StubHandler(_ => new HttpResponseMessage(HttpStatusCode.NotFound));
        var files = new SiteFilesFake(new Dictionary<string, string>());
        var services = new ServiceCollection();
        services.AddScoped(_ => new HttpClient(stub) { BaseAddress = new Uri("http://localhost/") });
        services.AddSingleton<ISiteFiles>(files);

        services.AddSiteAreas(areas => areas.PublicEvals("guide"));

        using var provider = services.BuildServiceProvider();
        using var scope = provider.CreateScope();
        await scope.ServiceProvider.GetRequiredService<PublishedRun>().FindRunAsync();
        Assert.Multiple(() =>
        {
            Assert.That(files.Asked, Is.EqualTo(new[] { "evals/guide.json" }));
            Assert.That(stub.Requests, Is.Empty, "no request goes over the site's address");
        });
    }

    /// <summary>A site that names only the public evals has no admin, and none is asked of it.</summary>
    [Test]
    public void ThePublicEvals_NeedNoAdmin()
    {
        var services = new ServiceCollection();

        Assert.DoesNotThrow(() => services.AddSiteAreas(areas => areas.PublicEvals("framework")));
    }

    /// <summary>The public evals alone never put the admin's eval pages in a site's router.</summary>
    [Test]
    public void ThePublicEvalsAlone_BringNoneOfTheAdminsPages()
    {
        var services = new ServiceCollection();

        services.AddSiteAreas(areas => areas.PublicEvals("guide"));

        Assert.That(AreasOf(services).PageAssemblies, Does.Not.Contain(EvalsLibrary.Assembly));
    }

    /// <summary>The admin's evals alone never put the public pages in a site's router.</summary>
    [Test]
    public void TheAdminsEvalsAlone_BringNoneOfThePublicPages()
    {
        var services = new ServiceCollection();

        services.AddSiteAreas(areas => areas.Admin(typeof(AdminLayout)).Evals());

        Assert.That(AreasOf(services).PageAssemblies, Does.Not.Contain(PublicEvalsLibrary.Assembly));
    }

    /// <summary>A site that names both has each library's pages in its router once.</summary>
    [Test]
    public void ASiteNamingBoth_HasEachLibrarysPagesOnce()
    {
        var services = new ServiceCollection();

        services.AddSiteAreas(areas => areas.Admin(typeof(AdminLayout)).Evals().PublicEvals("guide"));

        var evalsPages = AreasOf(services).PageAssemblies
            .Where(pages => pages == EvalsLibrary.Assembly || pages == PublicEvalsLibrary.Assembly);
        Assert.That(evalsPages, Is.EquivalentTo(new[] { EvalsLibrary.Assembly, PublicEvalsLibrary.Assembly }));
    }

    /// <summary>The areas a site's services were given.</summary>
    private static SiteAreas AreasOf(ServiceCollection services) =>
        (SiteAreas)services.Single(d => d.ServiceType == typeof(SiteAreas)).ImplementationInstance!;
}
