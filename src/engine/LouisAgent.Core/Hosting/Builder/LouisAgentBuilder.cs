using LouisAgent.Composition.Messages;
using LouisAgent.Composition.Packs;
using LouisAgent.Core.Agent.Catalog;
using LouisAgent.Core.Hosting.Builder.Messages;
using LouisAgent.Core.Hosting.Builder.Messages.Holes;

namespace LouisAgent.Core.Hosting.Builder;

/// <summary>
/// Where a host's program names what it is made of (F140): the catalogue it runs and the host's parts, in one call to
/// <see cref="LouisAgentStartup.AddLouisAgent"/>. It is a recipe, gone once the host is built.
/// </summary>
/// <remarks>
/// Builder (Gang of Four) with a Fluent Interface (Fowler), as the web side's <c>SiteAreasBuilder</c> is, Louis's
/// pick of three (2026-11-13: areas in one lambda), over Microsoft's chained <c>Add…</c> calls and a preset per kind
/// of host. A library adds its own part from outside as an extension method, since core can't name it. What goes into
/// the catalogue is named with <c>Add</c>, a part of the host is bare (Louis, 2026-11-29). The catalogue comes from
/// one source, whole or part by part, never both, so nothing is quietly merged.
/// </remarks>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0120-nothing-is-hand-wired-from-the-framework.md">ADR 0120: nothing is hand-wired from the framework</seealso>
/// <seealso href="https://refactoring.guru/design-patterns/builder">Builder (Refactoring.Guru)</seealso>
public sealed class LouisAgentBuilder
{
    private readonly CatalogEntries<IAgentIdentity> _identities = new("identity", nameof(AddIdentity));
    private readonly CatalogEntries<IAgentPack> _packs = new("pack", nameof(AddPack));
    private AgentCatalog? _whole;

    /// <summary>Adds a whole catalogue built elsewhere, in place of adding its parts one by one.</summary>
    public LouisAgentBuilder AddCatalog(AgentCatalog catalog)
    {
        _whole = catalog;
        return this;
    }

    /// <summary>Adds a pack the host built, with the settings the host owns.</summary>
    public LouisAgentBuilder AddPack(IAgentPack pack)
    {
        _packs.Add(pack);
        return this;
    }

    /// <summary>
    /// Asks for a pack by its type: the host's instance of it if there is one, else one built from it.
    /// </summary>
    public LouisAgentBuilder AddPack<TPack>() where TPack : IAgentPack
    {
        _packs.Add(typeof(TPack));
        return this;
    }

    /// <summary>Adds an identity the host built.</summary>
    public LouisAgentBuilder AddIdentity(IAgentIdentity identity)
    {
        _identities.Add(identity);
        return this;
    }

    /// <summary>Asks for an identity by its type, as a pack is asked for.</summary>
    public LouisAgentBuilder AddIdentity<TIdentity>() where TIdentity : IAgentIdentity
    {
        _identities.Add(typeof(TIdentity));
        return this;
    }

    /// <summary>
    /// The catalogue the host runs: the whole one given, else one of the parts added, checked as every catalogue is;
    /// with nothing added, core alone.
    /// </summary>
    public AgentCatalog BuildCatalog()
    {
        if (_whole is not null && (_identities.Any || _packs.Any))
        {
            var sources = new CatalogFromTwoSourcesHoles($"{nameof(AddPack)}, {nameof(AddIdentity)}");
            throw new AgentCatalogException(MessageText.Format(BuilderErrorMessage.CatalogFromTwoSources, sources));
        }

        return _whole ?? new AgentCatalog(_identities.Build(), _packs.Build());
    }
}
