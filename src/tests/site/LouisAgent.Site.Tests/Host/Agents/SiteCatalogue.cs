using LouisAgent.Agents.Guide;
using LouisAgent.Agents.Showroom;
using LouisAgent.Core.Agent.Catalog;
using LouisAgent.Core.Hosting.Builder;
using LouisAgent.Core.Hosting.EnvFiles;
using LouisAgent.Packs.Docs;
using LouisAgent.Packs.Leads;

namespace LouisAgent.Site.Tests.Host.Agents;

/// <summary>
/// louis-agent.dev's catalogue as its program builds it: the docs and the leads packs' instances, then the guide and
/// the showroom's three businesses, one line each. <see cref="SiteAgentsTests"/> holds that the program says the
/// same lines, so the tests that need the site's agents ask the catalogue the host really runs.
/// </summary>
public static class SiteCatalogue
{
    /// <summary>The catalogue with the docs and the leads settings given.</summary>
    public static AgentCatalog Of(DocsOptions docs, LeadsOptions leads) => new LouisAgentBuilder()
        .AddPack(new DocsPack(docs))
        .AddPack(new LeadsPack(leads))
        .AddGuide()
        .AddWheatfieldKitchen().AddKoringlandAttorneys().AddSeemeeuGuesthouse()
        .BuildCatalog();

    /// <summary>
    /// The catalogue with the settings the .env files and the environment give, as the host reads them.
    /// </summary>
    public static AgentCatalog FromEnvironment()
    {
        HostEnvironment.Load();
        return Of(DocsOptions.FromEnvironment(), LeadsOptions.FromEnvironment());
    }

    /// <summary>The catalogue with made-up settings, for a test that asks only who the site's agents are.</summary>
    public static AgentCatalog ForATest() =>
        Of(new DocsOptions { Root = "test-docs" }, new LeadsOptions { To = "a@example.test" });
}
