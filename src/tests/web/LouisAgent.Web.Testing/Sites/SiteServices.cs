using LouisAgent.Testing;
using LouisAgent.Web.Components.Areas;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.JSInterop;

namespace LouisAgent.Web.Testing.Sites;

/// <summary>
/// Builds a site's services from the areas it names, as a website has them and as a web view has them, the part of an
/// app that shows web pages, and refuses a service kept for the whole program that takes one kept per view. The
/// caller disposes what it gets.
/// </summary>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0120-nothing-is-hand-wired-from-the-framework.md">ADR 0120: nothing is hand-wired from the framework</seealso>
public static class SiteServices
{
    /// <summary>Where the site stands in a test.</summary>
    private const string Address = "http://localhost/";

    /// <summary>The page's address in a test, which nothing leaves.</summary>
    private sealed class LocalNavigation : NavigationManager
    {
        /// <summary>Stands at the site's root.</summary>
        public LocalNavigation() => Initialize(Address, Address);
    }

    /// <summary>As a website has them: one script runner and one address for the whole program.</summary>
    public static ServiceProvider BuildForWebsite(Action<SiteAreasBuilder> areas) =>
        Build(ServiceLifetime.Singleton, areas);

    /// <summary>As a web view has them: a script runner and an address for each view.</summary>
    public static ServiceProvider BuildForWebView(Action<SiteAreasBuilder> areas) =>
        Build(ServiceLifetime.Scoped, areas);

    /// <summary>What a host gives a site, its page's own parts living this long, then the site's areas.</summary>
    private static ServiceProvider Build(ServiceLifetime page, Action<SiteAreasBuilder> areas)
    {
        IServiceCollection services = new ServiceCollection();
        services.AddLogging();
        services.Add(ServiceDescriptor.Describe(typeof(IJSRuntime), typeof(RecordingJSRuntime), page));
        services.Add(ServiceDescriptor.Describe(typeof(NavigationManager), typeof(LocalNavigation), page));
        // One per view, as each site registers it. The fixture answers it, so no test leaves the machine.
        services.AddScoped(_ => new HttpClient(new StubHandler(FixtureApi.Answer)) { BaseAddress = new Uri(Address) });
        services.AddSiteAreas(areas);

        var checks = new ServiceProviderOptions
        {
            ValidateScopes = true,
            ValidateOnBuild = true
        };
        var site = services.BuildServiceProvider(checks);
        try
        {
            AskForEach(services, site);
            return site;
        }
        catch
        {
            // Refused, so nobody gets it to dispose.
            site.Dispose();
            throw;
        }
    }

    /// <summary>
    /// Asks for every service once in a view of its own, since .NET can't check what a factory takes until it runs.
    /// </summary>
    private static void AskForEach(IServiceCollection services, IServiceProvider site)
    {
        using var view = site.CreateScope();

        // An open generic, such as a logger of anything, can't be asked for until its type is named.
        foreach (var service in services.Select(service => service.ServiceType).Distinct())
            if (!service.IsGenericTypeDefinition)
                _ = view.ServiceProvider.GetServices(service).ToList();
    }
}
