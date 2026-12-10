using LouisAgent.Abstractions.Sites;
using LouisAgent.Api.Site;
using LouisAgent.Core.Agent;
using LouisAgent.Core.Config.Limits;
using LouisAgent.Api.Site.Places;
using LouisAgent.Api.Site.Rendering;
using LouisAgent.Core.Config;
using LouisAgent.Core.Hosting;
using LouisAgent.Core.Hosting.Engines;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.AspNetCore.Components.Rendering;
using Microsoft.Extensions.FileProviders;

namespace LouisAgent.Api.Tests.Site.Places;

/// <summary>
/// The agent gets the address of every place, so it can go from one page to another and pick a place, with no
/// hand-kept map. The site's own pages, rendered as the
/// prerender renders them, are read into an index of every place: each section, card and piece at its own address
/// (ADR 0107), with its heading and its first words, so the guide can find one on any page.
/// </summary>
public class SitePlacesTests
{
    /// <summary>A page with a section, a piece and a card, as the framework's web draws them.</summary>
    [Route("/places")]
    public sealed class PlacesPage : ComponentBase
    {
        /// <summary>The page's markup: a band with its topic and heading, a stat piece, and a card.</summary>
        private const string Markup = """
                                      <section id="intro" class="band"><p class="topic reveal">How it answers</p>
                                      <h2>Every question, day and night</h2>
                                      <article class="panel stat" id="0-66-0-13" data-piece><span class="stat-value chrome">$0.66 → $0.13</span><span class="stat-note">a benchmark run before and after prompt caching</span></article>
                                      <button type="button" id="the-guide" data-card data-piece class="card-summary"><span class="card-title">The guide</span><span>Louis in the corner</span></button></section>
                                      """;

        /// <summary>Draws the page's markup.</summary>
        protected override void BuildRenderTree(RenderTreeBuilder builder) => builder.AddMarkupContent(0, Markup);
    }

    /// <summary>The index over this assembly's routed pages, the landing's places under the home word.</summary>
    private static SitePlaces Index() =>
        new(SiteRoutes.Of(typeof(SitePlacesTests).Assembly, "home"),
            new PagePrerenderer(_ => { }, new NullFileProvider()));

    /// <summary>Each section, piece and card of a page is a place at its own address, by its heading.</summary>
    [Test]
    public async Task EveryPlaceOfAPage_IsIndexed_AtItsAddress()
    {
        var places = await Index().AllAsync();

        Assert.That(places.Where(place => place.Address.StartsWith("/places/", StringComparison.Ordinal)),
            Is.EqualTo(new[]
            {
                new SitePlace("/places/intro", "How it answers", SitePlaceKind.Section,
                    "How it answers Every question, day and night $0.66 → $0.13 a benchmark run before and after " +
                    "prompt caching The guide Louis in the corner"),
                new SitePlace("/places/0-66-0-13", "$0.66 → $0.13", SitePlaceKind.Piece,
                    "$0.66 → $0.13 a benchmark run before and after prompt caching"),
                new SitePlace("/places/the-guide", "The guide", SitePlaceKind.Card, "The guide Louis in the corner"),
            }));
    }

    /// <summary>
    /// Mapping a site hands its places to the agent's tools, with no line in the site's program (ADR 0120): the
    /// engines' context finds them.
    /// </summary>
    [Test]
    public async Task MappingASite_GivesTheAgentItsPlaces()
    {
        var options = new AgentOptions { WorkspaceRoot = Path.GetTempPath() };
        var parts = new AgentEngineFactoryParts(new FakeChatClient(), options,
            new AgentEngineParts(new EngineLimits()));
        var engines = new AgentEngineFactory(parts);
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseTestServer();
        builder.Services.AddSingleton(engines);
        await using var app = builder.Build();
        bool before = engines.Context.Places.HasSite;

        app.MapLouisAgentSite(typeof(SitePlacesTests).Assembly, _ => { }, home: "home");
        var found = await ((ISitePlaces)engines.Context.Places).FindAsync("caching", 1);

        Assert.Multiple(() =>
        {
            Assert.That(before, Is.False);
            Assert.That(found.Select(place => place.Address), Is.EqualTo(new[] { "/places/0-66-0-13" }));
        });
    }

    /// <summary>A search finds the place whose words hold the visitor's, its heading first.</summary>
    [Test]
    public async Task FindingWords_GivesThePlacesThatHoldThem()
    {
        var found = await Index().FindAsync("prompt caching", 2);

        Assert.That(found.Select(place => place.Address),
            Is.EqualTo(new[] { "/places/0-66-0-13", "/places/intro" }));
    }

    /// <summary>
    /// A page that fails to render (the site pages' test has one, /broken) is left out, the rest kept.
    /// </summary>
    [Test]
    public async Task APageThatFails_IsLeftOut()
    {
        var addresses = (await Index().AllAsync()).Select(place => place.Address).ToList();

        Assert.Multiple(() =>
        {
            Assert.That(addresses, Has.None.StartsWith("/broken"));
            Assert.That(addresses, Has.Some.StartsWith("/places/").And.Some.EqualTo("/sample/top"));
        });
    }
}
