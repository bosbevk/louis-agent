using LouisAgent.Core.Hosting.Builder;
using LouisAgent.Identities.Framework;
using LouisAgent.Packs.Docs;
using LouisAgent.Packs.Site;

namespace LouisAgent.Agents.Framework;

/// <summary>The framework Orbi, added to a host with one line: the one method that knows what it needs.</summary>
/// <remarks>
/// A Facade over the framework's identity and its packs. It asks for each pack by type with no settings: the site pack
/// takes none and is built once, and the docs pack takes settings, so it is the host's instance, and a host that
/// forgets it stops at start-up with the settings named.
/// </remarks>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0137-a-host-composes-through-one-builder.md">ADR 0137: a host composes through one builder</seealso>
public static class FrameworkAgent
{
    /// <summary>Adds the framework Orbi: the docs and the site packs, and its identity.</summary>
    public static LouisAgentBuilder AddFrameworkOrbi(this LouisAgentBuilder agent) => agent
        .AddPack<DocsPack>()
        .AddPack<SitePack>()
        .AddIdentity<FrameworkIdentity>();
}
