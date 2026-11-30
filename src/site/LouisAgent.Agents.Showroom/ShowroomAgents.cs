using LouisAgent.Core.Hosting.Builder;
using LouisAgent.Identities.Showroom;
using LouisAgent.Packs.Leads;
using LouisAgent.Packs.Site;

namespace LouisAgent.Agents.Showroom;

/// <summary>
/// The showroom's three made-up businesses, each added to a host with one line: its own business's identity from the
/// shared library, and the packs every business asks for.
/// </summary>
/// <remarks>
/// A Facade per business over the shared identity library and its packs. Each method adds only its own business, so
/// a host shows the businesses it names and no other, and the packs they share are held once: the site pack built
/// once, the leads pack the host's instance.
/// </remarks>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0137-a-host-composes-through-one-builder.md">ADR 0137: a host composes through one builder</seealso>
public static class ShowroomAgents
{
    /// <summary>Adds Wheatfield Kitchen, the restaurant: the leads and the site packs, and its identity.</summary>
    public static LouisAgentBuilder AddWheatfieldKitchen(this LouisAgentBuilder agent) =>
        agent.AddBusinessPacks().AddIdentity<RestaurantIdentity>();

    /// <summary>Adds Koringland Attorneys, the law practice: the leads and the site packs, and its identity.</summary>
    public static LouisAgentBuilder AddKoringlandAttorneys(this LouisAgentBuilder agent) =>
        agent.AddBusinessPacks().AddIdentity<LawPracticeIdentity>();

    /// <summary>Adds Seemeeu Guesthouse: the leads and the site packs, and its identity.</summary>
    public static LouisAgentBuilder AddSeemeeuGuesthouse(this LouisAgentBuilder agent) =>
        agent.AddBusinessPacks().AddIdentity<GuesthouseIdentity>();

    /// <summary>The packs every business asks for, by type with no settings: the leads and the site.</summary>
    private static LouisAgentBuilder AddBusinessPacks(this LouisAgentBuilder agent) => agent
        .AddPack<LeadsPack>()
        .AddPack<SitePack>();
}
