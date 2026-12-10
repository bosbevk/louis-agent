using LouisAgent.Api.Endpoints.Routing;
using LouisAgent.Api.Hosting;
using LouisAgent.Core.Config.Settings;
using LouisAgent.Core.Hosting.Builder;
using LouisAgent.Testing.Settings;
using LouisAgent.SiteNow.Hosting;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace LouisAgent.SiteNow.Tests.Hosting;

/// <summary>
/// One line on a host's builder gives it the /now report: the cache, its Notion and GitHub readers, ready to be asked,
/// and the route, open to anyone, on the API's group in the routes stage. Nothing here calls GitHub.
/// </summary>
public class NowPartTests
{
    /// <summary>Both readers take their tokens from the part's own section of the host's configuration, trimmed.</summary>
    [Test]
    public async Task TheReader_TakesItsTokenFromTheNowSection()
    {
        var web = WebApplication.CreateBuilder();
        web.Configuration.AddInMemoryCollection([
            KeyValuePair.Create<string, string?>("Now:GitHubToken", " t "),
            KeyValuePair.Create<string, string?>("Now:NotionApiToken", " ntn_read_only ")
        ]);
        new LouisAgentBuilder(web.Services, web.Configuration).SiteNow();

        await using var app = web.Build();

        Assert.Multiple(() =>
        {
            Assert.That(app.Services.GetRequiredService<GitHubRepo>().Options.GitHubToken, Is.EqualTo("t"));
            Assert.That(app.Services.GetRequiredService<NowOptions>().NotionApiToken, Is.EqualTo("ntn_read_only"));
        });
    }

    /// <summary>The /now reader's section is recorded with its options type.</summary>
    [Test]
    public void TheNowSection_IsRecorded()
    {
        var agent = new LouisAgentBuilder();

        agent.SiteNow();

        Assert.That(Sections.BoundIn(agent.Services),
            Is.EqualTo(new[] { new BoundSection(NowOptions.Section, typeof(NowOptions)) }));
    }

    /// <summary>
    /// The part gives the host a cache it can build, with what the cache needs, and one cache for all.
    /// </summary>
    [Test]
    public async Task ThePart_GivesTheHostOneCache()
    {
        var web = WebApplication.CreateBuilder();
        new LouisAgentBuilder(web.Services, web.Configuration).SiteNow();

        await using var app = web.Build();

        var first = app.Services.GetRequiredService<NowCache>();
        var second = app.Services.GetRequiredService<NowCache>();
        Assert.That(second, Is.SameAs(first));
    }

    /// <summary>
    /// The reader's client is the host's: the host holds it under a key of its own, so no other part is handed it,
    /// and lets it go when it shuts down. A call on it after that is refused before it leaves.
    /// </summary>
    [Test]
    public async Task TheHost_OwnsTheReadersClient_AndLetsItGoWhenItShutsDown()
    {
        var web = WebApplication.CreateBuilder();
        new LouisAgentBuilder(web.Services, web.Configuration).SiteNow();
        var app = web.Build();
        var clients = web.Services.Where(service => service.ServiceType == typeof(HttpClient)).ToList();
        Assert.That(clients, Has.Count.EqualTo(2).And.All.Property(nameof(ServiceDescriptor.IsKeyedService)).True);
        var heldClients = clients.Select(descriptor => app.Services.GetRequiredKeyedService<HttpClient>(descriptor.ServiceKey)).ToArray();
        app.Services.GetRequiredService<NowCache>();

        await app.DisposeAsync();

        foreach (var client in heldClients)
        {
            using var anyCall = new HttpRequestMessage(HttpMethod.Get, "https://api.github.com/");
            Assert.That(() => client.SendAsync(anyCall), Throws.InstanceOf<ObjectDisposedException>());
        }
    }

    /// <summary>The part's route is added in the routes stage, where the API's group is handed out.</summary>
    [Test]
    public void ThePart_AddsItsRoute_InTheRoutesStage()
    {
        var services = new ServiceCollection();

        new LouisAgentBuilder(services, new ConfigurationBuilder().Build()).SiteNow();

        var stages = services.Where(service => service.ServiceType == typeof(HostPart))
            .Select(service => ((HostPart)service.ImplementationInstance!).Stage);
        Assert.That(stages, Is.EqualTo(new[] { HostStage.Routes }));
    }

    /// <summary>
    /// On the API's group, the report is <c>GET /v1/site/now</c>, beside the site's other open routes, open to anyone,
    /// since the page is public.
    /// </summary>
    [Test]
    public async Task TheRoute_IsGetSiteNow_OpenToAnyone()
    {
        var web = WebApplication.CreateBuilder();
        new LouisAgentBuilder(web.Services, web.Configuration).SiteNow();
        await using var app = web.Build();

        // On a /v1 group, as the API hands the routes stage one.
        app.MapGroup("/v1").MapSiteNow();

        var routes = ((IEndpointRouteBuilder)app).DataSources.SelectMany(source => source.Endpoints)
            .OfType<RouteEndpoint>().Where(route => route.RoutePattern.RawText == "/v1/site/now").ToList();
        Assert.Multiple(() =>
        {
            Assert.That(routes.SelectMany(route => route.Metadata.GetMetadata<HttpMethodMetadata>()!.HttpMethods),
                Is.EqualTo(new[] { "GET" }));
            Assert.That(routes.Select(RouteAccessExtensions.AccessOf), Is.EqualTo(new[] { RouteAccess.Open }));
        });
    }
}
