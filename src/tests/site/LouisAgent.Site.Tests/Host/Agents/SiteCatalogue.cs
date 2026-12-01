using LouisAgent.Agents.Guide;
using LouisAgent.Agents.Showroom;
using LouisAgent.Core.Agent.Catalog;
using LouisAgent.Core.Hosting.Builder;
using LouisAgent.Core.Hosting.EnvFiles;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace LouisAgent.Site.Tests.Host.Agents;

/// <summary>
/// louis-agent.dev's catalogue as its program builds it: the guide and the showroom's three businesses, one line
/// each, their packs' settings read from the host's configuration. <see cref="SiteAgentsTests"/> holds that the
/// program says the same lines, so the tests that need the site's agents ask the catalogue the host really runs.
/// </summary>
public static class SiteCatalogue
{
    /// <summary>The catalogue the site's program builds, its packs' settings read from this configuration.</summary>
    public static AgentCatalog Of(IConfiguration configuration) =>
        new LouisAgentBuilder(new ServiceCollection(), configuration)
            .AddGuide()
            .AddWheatfieldKitchen().AddKoringlandAttorneys().AddSeemeeuGuesthouse()
            .BuildCatalog();

    /// <summary>
    /// The catalogue with the settings the .env files and the environment give, as the host reads them.
    /// </summary>
    public static AgentCatalog FromEnvironment()
    {
        HostEnvironment.Load();
        return Of(new ConfigurationBuilder().AddEnvironmentVariables().Build());
    }

    /// <summary>The catalogue with made-up settings, for a test that asks only who the site's agents are.</summary>
    public static AgentCatalog ForATest() =>
        Of(new ConfigurationBuilder()
            .AddInMemoryCollection([
                new KeyValuePair<string, string?>("Packs:Docs:Root", "test-docs"),
                new KeyValuePair<string, string?>("Packs:Leads:To", "a@example.test")
            ])
            .Build());
}
