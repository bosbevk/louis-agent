using LouisAgent.Core.Hosting.Builder;
using LouisAgent.Identities.Guide;
using LouisAgent.Packs.Docs;
using LouisAgent.Packs.Leads;
using LouisAgent.Packs.Site;

namespace LouisAgent.Agents.Guide;

/// <summary>The guide in louis-agent.dev's corner, added to a host with one line.</summary>
/// <remarks>
/// A Facade over the guide's identity and its packs. It asks for each pack by type with no settings: the site pack
/// takes none and is built once, and the docs and the leads packs take settings, so they are the host's instances,
/// and a host that forgets one stops at start-up with the settings named.
/// </remarks>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0137-a-host-composes-through-one-builder.md">ADR 0137: a host composes through one builder</seealso>
public static class GuideAgent
{
    /// <summary>Adds the guide: the docs, the leads and the site packs, and its identity.</summary>
    public static LouisAgentBuilder AddGuide(this LouisAgentBuilder agent) => agent
        .AddPack<DocsPack>()
        .AddPack<LeadsPack>()
        .AddPack<SitePack>()
        .AddIdentity<GuideIdentity>();
}
