using LouisAgent.Web.Components.Areas;
using LouisAgent.Web.Testing.Sites;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.JSInterop;

namespace LouisAgent.Web.Tests.Testing;

/// <summary>
/// A site's services built as a website has them and as a web view has them: what a site keeps for the whole program
/// may hold the page's script runner on a website, and never in a web view.
/// </summary>
public class SiteServicesTests
{
    /// <summary>A service that holds on to the page's script runner.</summary>
    private sealed class ScriptKeeper(IJSRuntime js)
    {
        /// <summary>The script runner it was given.</summary>
        public IJSRuntime Js { get; } = js;
    }

    /// <summary>A service that holds on to the connection to the site's API.</summary>
    private sealed class ConnectionKeeper(HttpClient http)
    {
        /// <summary>The connection it was given.</summary>
        public HttpClient Http { get; } = http;
    }

    /// <summary>A service that takes everything the helper gives a site from its host.</summary>
    private sealed class HostReader(
        IJSRuntime js,
        NavigationManager navigation,
        HttpClient http,
        ILogger<SiteServicesTests> log)
    {
        /// <summary>All it was given, each one there.</summary>
        public object[] Given { get; } = [js, navigation, http, log];
    }

    /// <summary>One script runner for the whole program can't belong to one view, so .NET's checks refuse it.</summary>
    [Test]
    public void AProgramWideServiceThatTakesTheScriptRunner_IsRefusedAsAWebView()
    {
        var areas = OwnArea(services => services.AddSingleton<ScriptKeeper>());

        // The refusal names this very service, so another one refused beside it can't turn the test green.
        Assert.That(() => SiteServices.BuildForWebView(areas),
            Throws.InstanceOf<AggregateException>().With.Message.Contains(Held<IJSRuntime, ScriptKeeper>()));
    }

    /// <summary>The same service is fine on a website, where the browser's page is the whole program.</summary>
    [Test]
    public void AProgramWideServiceThatTakesTheScriptRunner_IsAcceptedAsAWebsite()
    {
        var areas = OwnArea(services => services.AddSingleton<ScriptKeeper>());

        ServiceProvider? website = null;
        Assert.That(() => website = SiteServices.BuildForWebsite(areas), Throws.Nothing);
        using (website)
        {
            Assert.That(website!.GetRequiredService<ScriptKeeper>().Js,
                Is.SameAs(website!.GetRequiredService<IJSRuntime>()));
        }
    }

    /// <summary>The connection is one per view on both, as every site registers it.</summary>
    [Test]
    public void AProgramWideServiceThatTakesTheConnection_IsRefusedAsBoth()
    {
        var areas = OwnArea(services => services.AddSingleton<ConnectionKeeper>());
        string refusal = Held<HttpClient, ConnectionKeeper>();

        Assert.Multiple(() =>
        {
            Assert.That(() => SiteServices.BuildForWebsite(areas),
                Throws.InstanceOf<AggregateException>().With.Message.Contains(refusal), "as a website");
            Assert.That(() => SiteServices.BuildForWebView(areas),
                Throws.InstanceOf<AggregateException>().With.Message.Contains(refusal), "as a web view");
        });
    }

    /// <summary>
    /// A service made by a factory hides what it takes until it is asked for, so a view asks for every one, and what
    /// it hid is refused as well.
    /// </summary>
    [Test]
    public void AProgramWideServiceAFactoryMakes_IsRefusedAsAWebView()
    {
        var areas = OwnArea(services =>
            services.AddSingleton(provider => new ScriptKeeper(provider.GetRequiredService<IJSRuntime>())));

        Assert.That(() => SiteServices.BuildForWebView(areas),
            Throws.InvalidOperationException.With.Message.Contains($"scoped service '{typeof(IJSRuntime)}' from root"));
    }

    /// <summary>A service kept per view may take all a host gives, and a view gets it whole on a website.</summary>
    [Test]
    public void AServicePerViewThatTakesAllAHostGives_IsBuiltAsAWebsite()
    {
        var areas = OwnArea(services => services.AddScoped<HostReader>());

        ServiceProvider? website = null;
        Assert.That(() => website = SiteServices.BuildForWebsite(areas), Throws.Nothing);
        using (website)
        {
            using var view = website!.CreateScope();
            Assert.That(view.ServiceProvider.GetRequiredService<HostReader>().Given, Has.All.Not.Null);
        }
    }

    /// <summary>An area of the site's own that registers these services.</summary>
    private static Action<SiteAreasBuilder> OwnArea(Action<IServiceCollection> services) =>
        areas => areas.Add(new SiteArea("a-sites-own", services, []));

    /// <summary>What .NET says of a program-wide service that takes one kept per view, both named.</summary>
    private static string Held<TPerView, TProgramWide>() =>
        $"'{typeof(TPerView)}' from singleton '{typeof(TProgramWide)}'";
}
