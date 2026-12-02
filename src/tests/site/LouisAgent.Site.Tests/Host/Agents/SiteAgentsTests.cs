using LouisAgent.Abstractions.Agents;
using LouisAgent.Abstractions.Packs;
using LouisAgent.Core.Delegation.Addresses;
using LouisAgent.Identities.Guide;

namespace LouisAgent.Site.Tests.Host.Agents;

/// <summary>
/// louis-agent.dev's host adds its agents with one line each, the guide first, and the packs they share are held
/// once, each built by the builder with its settings from the host's configuration.
/// </summary>
public class SiteAgentsTests
{
    /// <summary>
    /// The site's four agents, the guide first so it is the default, on exactly the guide's three packs, each held
    /// once.
    /// </summary>
    [Test]
    public void TheSite_AddsItsFourAgents_TheGuideFirst_OnThreePacksHeldOnce()
    {
        var catalog = SiteCatalogue.ForATest();
        var guide = new GuideIdentity();

        Assert.Multiple(() =>
        {
            Assert.That(catalog.Identities.Select(identity => identity.Name), Is.EqualTo(new[]
            {
                guide.Name, "wheatfield-kitchen", "koringland-attorneys", "seemeeu-guesthouse"
            }));
            Assert.That(catalog.Packs.Select(pack => pack.Name), Is.EquivalentTo(guide.Packs),
                "every pack the guide names, each once");
            Assert.That(catalog.Identities.SelectMany(identity => identity.Packs).Distinct(),
                Is.SubsetOf(guide.Packs), "no identity on the site reaches a pack the guide doesn't load");
        });
    }

    /// <summary>The guide calls each of the showroom's businesses this site runs, and no other.</summary>
    [Test]
    public void TheGuide_CallsTheShowroomsBusinesses_EachOneThisSiteRuns()
    {
        var identities = SiteCatalogue.ForATest().Identities;
        IAgentIdentity guide = new GuideIdentity();
        var showroom = identities.Where(identity => identity.IsDemonstration).Select(identity => identity.Name);

        Assert.That(guide.Calls, Is.EquivalentTo(showroom), "the businesses, no more");
        foreach (string call in guide.Calls)
            Assert.That(AgentAddress.TryParse(call, out var address) &&
                        AgentAddresses.Resolve(address, identities, out _) is { Kind: AddressKind.Identity },
                Is.True, call);
    }

    /// <summary>
    /// The program serves the site, its evals and its budgets, adds the guide and the three businesses with one line
    /// each, and writes no catalogue of its own and no pack's settings: the builder reads those.
    /// </summary>
    [Test]
    public void TheProgram_AddsItsAgents_OneLineEach_AndWritesNoCatalogue()
    {
        // The program and the composition it hands the builder, read as one.
        string program = string.Concat(
            File.ReadAllText(Path.Combine(TestPaths.RepoRoot, "src/site/LouisAgent.SiteApi/Program.cs")),
            File.ReadAllText(Path.Combine(TestPaths.RepoRoot, "src/site/LouisAgent.SiteApi/SiteApiComposition.cs")));

        Assert.Multiple(() =>
        {
            Assert.That(program, Does.Contain(".Site<LouisAgent.Site.App>(").And.Contain(".Api()"));
            Assert.That(program, Does.Contain(".Evals()").And.Contain(".Budgets()"));
            Assert.That(program, Does.Not.Contain("new DocsPack(").And.Not.Contain("new LeadsPack("));
            Assert.That(program, Does.Contain(".AddGuide()").And.Contain(".AddWheatfieldKitchen()")
                .And.Contain(".AddKoringlandAttorneys()").And.Contain(".AddSeemeeuGuesthouse()"));
            Assert.That(program, Does.Not.Contain("AddCatalog("));
            Assert.That(program, Does.Contain("app.UseLouisAgent();"));
            Assert.That(program, Does.Not.Contain("Accounts"));
        });
    }
}
