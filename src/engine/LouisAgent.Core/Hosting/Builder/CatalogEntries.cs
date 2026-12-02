using LouisAgent.Abstractions.Messages;
using LouisAgent.Choices;
using LouisAgent.Core.Agent.Catalog;
using LouisAgent.Core.Hosting.Builder.Messages;
using LouisAgent.Core.Hosting.Builder.Messages.Holes;
using LouisAgent.Core.Hosting.Builder.Messages.Holes.Settings;
using LouisAgent.Core.Hosting.Builder.PackSettings;

namespace LouisAgent.Core.Hosting.Builder;

/// <summary>
/// The packs, or the identities, a host asked for, each kept by its type in the order first asked (F140.1): the same
/// type is one part, the instance the host added is the one kept, and a type is built only when nobody added it.
/// </summary>
/// <remarks>
/// One class for both, so a pack and an identity keep the same rules from one place. A type is resolved when the
/// catalogue is built, not when it is asked for, so an agent may ask before or after the host adds the instance.
/// Louis's pick for settings (2026-11-29, "option 1, with removal of the new() constraint"): the host adds a part with
/// settings as an instance, and a type with no parameterless constructor and no instance stops start-up by name.
/// </remarks>
/// <param name="part">Which kind of part this holds, as a refusal names it.</param>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0137-a-host-composes-through-one-builder.md">ADR 0137: a host composes through one builder</seealso>
internal sealed class CatalogEntries<TPart>(CatalogPart part) where TPart : class
{
    private readonly List<Type> _order = [];
    private readonly Dictionary<Type, TPart?> _instances = [];

    /// <summary>Whether anything was added at all.</summary>
    public bool HasAny => _order.Count > 0;

    /// <summary>The builder's call that adds one of these, as a refusal names it.</summary>
    public string AddCall => part switch
    {
        CatalogPart.Pack => nameof(LouisAgentBuilder.AddPack),
        CatalogPart.Identity => nameof(LouisAgentBuilder.AddIdentity),
        _ => throw new ArgumentOutOfRangeException(nameof(part), part, null)
    };

    /// <summary>Keeps the instance the host built; a second instance of its type stops the host.</summary>
    public void Add(TPart added)
    {
        var type = added.GetType();
        if (_instances.TryGetValue(type, out var kept) && kept is not null)
        {
            var twice = new AddedTwiceHoles(part.Wire(), type.Name);
            throw new AgentCatalogException(MessageText.Format(BuilderErrorMessage.AddedTwice, twice));
        }

        Remember(type);
        _instances[type] = added;
    }

    /// <summary>
    /// Asks for a part by its type, to be built or matched to the host's instance later; an abstract type, which
    /// nothing can be built from, stops the host at once.
    /// </summary>
    public void Add(Type type)
    {
        if (type.IsAbstract)
        {
            var abstractType = new AbstractTypeAskedForHoles(part.Wire(), type.Name);
            throw new AgentCatalogException(MessageText.Format(BuilderErrorMessage.AbstractTypeAskedFor, abstractType));
        }

        Remember(type);
        _instances.TryAdd(type, null);
    }

    /// <summary>
    /// Every part, in the order first asked for: the host's instance, else one built from its type, with the
    /// settings it takes read from the host's configuration.
    /// </summary>
    public IReadOnlyList<TPart> Build(PackOptionsBinding settings) =>
        [.. _order.Select(type => _instances[type] ?? Construct(type, settings))];

    /// <summary>
    /// Notes a type the first time it is asked for, so the catalogue keeps the order they were named in.
    /// </summary>
    private void Remember(Type type)
    {
        if (!_instances.ContainsKey(type))
            _order.Add(type);
    }

    /// <summary>
    /// Builds a part from the constructor that takes its settings, read from the host's configuration, else from its
    /// parameterless one; or stops the host saying how to add it.
    /// </summary>
    private TPart Construct(Type type, PackOptionsBinding settings)
    {
        if (settings.ArgumentsFor(type) is { } arguments) return (TPart)Activator.CreateInstance(type, arguments)!;
        if (type.GetConstructor(Type.EmptyTypes) is not null) return (TPart)Activator.CreateInstance(type)!;

        var needed = new NeedsItsSettingsHoles(part.Wire(), type.Name, AddCall);
        throw new AgentCatalogException(MessageText.Format(BuilderErrorMessage.NeedsItsSettings, needed));
    }
}
