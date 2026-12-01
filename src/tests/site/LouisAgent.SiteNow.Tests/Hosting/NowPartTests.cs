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
/// One line on a host's builder gives it the /now report: the cache and what it reads GitHub with, ready to be asked,
/// and the route, open to anyone, on the API's group in the routes stage. Nothing here calls GitHub.
/// </summary>
public class NowPartTests
{
    /// <summary>The /now reader's section is recorded with its options type.</summary>
    [Test]
    public void TheNowSection_IsRecorded()
    {
        var agent = new LouisAgentBuilder();

        agent.SiteNow(NowOptions.Unset);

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
        new LouisAgentBuilder(web.Services, web.Configuration).SiteNow(NowOptions.Unset);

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
        new LouisAgentBuilder(web.Services, web.Configuration).SiteNow(NowOptions.Unset);
        var app = web.Build();
        var clients = web.Services.Where(service => service.ServiceType == typeof(HttpClient)).ToList();
        Assert.That(clients, Has.Count.EqualTo(1).And.All.Property(nameof(ServiceDescriptor.IsKeyedService)).True);
        var client = app.Services.GetRequiredKeyedService<HttpClient>(clients[0].ServiceKey);
        app.Services.GetRequiredService<NowCache>();

        await app.DisposeAsync();

        using var anyCall = new HttpRequestMessage(HttpMethod.Get, "https://api.github.com/");
        Assert.That(() => client.SendAsync(anyCall), Throws.InstanceOf<ObjectDisposedException>());
    }

    /// <summary>The part's route is added in the routes stage, where the API's group is handed out.</summary>
    [Test]
    public void ThePart_AddsItsRoute_InTheRoutesStage()
    {
        var services = new ServiceCollection();

        new LouisAgentBuilder(services, new ConfigurationBuilder().Build()).SiteNow(NowOptions.Unset);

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
        new LouisAgentBuilder(web.Services, web.Configuration).SiteNow(NowOptions.Unset);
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
