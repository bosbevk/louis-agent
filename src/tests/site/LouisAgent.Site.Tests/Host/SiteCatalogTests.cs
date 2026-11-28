using LouisAgent.Composition.Agents;
using LouisAgent.Composition.Packs;
using LouisAgent.Core.Agent.Catalog;
using LouisAgent.Core.Delegation.Addresses;
using LouisAgent.Identities.Guide;
using LouisAgent.Packs.Docs;
using LouisAgent.Packs.Leads;
using LouisAgent.SiteApi;

namespace LouisAgent.Site.Tests.Host;

/// <summary>
/// The framework's site runs on a host of its own (F124), and the public site reaches only what that host names: the
/// guide in the corner and its three packs, never the coding agent's shell, files or git.
/// </summary>
public class SiteCatalogTests
{
    /// <summary>
    /// The guide is the first identity, so it is the default, and the packs are exactly its three: the showroom's
    /// businesses (F128.2) use only the leads pack, one of them, and open only with the site's key.
    /// </summary>
    [Test]
    public void TheCatalogue_IsTheGuideFirst_OnItsThreePacks()
    {
        var packs = SiteCatalog.Packs(new DocsOptions { Root = "test-docs" },
            new LeadsOptions { To = "a@example.test" });
        var guide = new GuideIdentity();

        Assert.Multiple(() =>
        {
            Assert.That(SiteCatalog.Identities[0].Name, Is.EqualTo(guide.Name));
            Assert.That(packs.Select(pack => pack.Name), Is.EquivalentTo(guide.Packs), "every pack it names, no more");
            Assert.That(SiteCatalog.Identities.SelectMany(identity => identity.Packs).Distinct(),
                Is.SubsetOf(guide.Packs), "no identity on the site reaches a pack the guide doesn't load");
        });
    }

    /// <summary>
    /// The catalogue builds as the host builds it, so the host starts (F128.2: the showroom's three voices once shared
    /// one prompts folder, each prompt was registered three times, and the host stopped at start-up).
    /// </summary>
    [Test]
    public void TheCatalogue_Builds_AsTheHostBuildsIt()
    {
        var packs = SiteCatalog.Packs(new DocsOptions { Root = "test-docs" },
            new LeadsOptions { To = "a@example.test" });

        Assert.DoesNotThrow(() => _ = new AgentCatalog(SiteCatalog.Identities, packs));
    }

    /// <summary>
    /// The guide may ask the showroom's three businesses, and nobody else (F127.3.1 step 5), and each address it
    /// names reaches a business this site runs, in its own voice.
    /// </summary>
    [Test]
    public void TheGuide_CallsTheShowroomsBusinesses_EachOneThisSiteRuns()
    {
        IAgentIdentity guide = new GuideIdentity();
        var showroom = SiteCatalog.Identities.Where(identity => identity.IsDemonstration)
            .Select(identity => identity.Name);

        Assert.That(guide.Calls, Is.EquivalentTo(showroom), "the businesses, no more");
        foreach (string call in guide.Calls)
            Assert.That(AgentAddress.TryParse(call, out var address) &&
                        AgentAddresses.Resolve(address, SiteCatalog.Identities, out _) is
                        { Kind: AddressKind.Identity }, Is.True, call);
    }

    /// <summary>
    /// The program serves the site as HTML, the API the guide's chat uses, the evals of its agents behind the admin
    /// key (ADR 0134) and its budgets (F7.1), a visitor's own day among them, and opts into nothing else: no accounts.
    /// </summary>
    [Test]
    public void TheProgram_ServesTheSite_ItsEvals_AndItsBudgets_AndNothingElse()
    {
        string program = File.ReadAllText(Path.Combine(TestPaths.RepoRoot,
            "src/site/LouisAgent.SiteApi/Program.cs"));

        Assert.Multiple(() =>
        {
            Assert.That(program, Does.Contain("MapLouisAgentSite(typeof(LouisAgent.Site.App).Assembly"));
            Assert.That(program, Does.Contain("MapLouisAgentApi(host)").And.Contain("SiteCatalog.Create()"));
            Assert.That(program, Does.Contain("AddLouisAgentEvals(host").And.Contain("MapLouisAgentEvals(adminKey)"));
            Assert.That(program,
                Does.Contain("AddLouisAgentBudgets(host)").And.Contain("MapLouisAgentBudgets(adminKey)"));
            Assert.That(program, Does.Not.Contain("Accounts"));
        });
    }
}
