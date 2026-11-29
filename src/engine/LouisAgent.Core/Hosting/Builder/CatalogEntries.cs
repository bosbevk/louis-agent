using LouisAgent.Composition.Messages;
using LouisAgent.Core.Agent.Catalog;
using LouisAgent.Core.Hosting.Builder.Messages;
using LouisAgent.Core.Hosting.Builder.Messages.Holes;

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
/// <param name="kind">What a part is, in a refusal: <c>pack</c> or <c>identity</c>.</param>
/// <param name="add">The call the host adds one with, in a refusal: <c>AddPack</c> or <c>AddIdentity</c>.</param>
internal sealed class CatalogEntries<TPart>(string kind, string add) where TPart : class
{
    private readonly List<Type> _order = [];
    private readonly Dictionary<Type, TPart?> _instances = [];

    /// <summary>Whether anything was added at all.</summary>
    public bool Any => _order.Count > 0;

    /// <summary>Keeps the instance the host built; a second instance of its type stops the host.</summary>
    public void Add(TPart part)
    {
        var type = part.GetType();
        if (_instances.TryGetValue(type, out var added) && added is not null)
        {
            var twice = new AddedTwiceHoles(kind, type.Name);
            throw new AgentCatalogException(MessageText.Format(BuilderErrorMessage.AddedTwice, twice));
        }

        Remember(type);
        _instances[type] = part;
    }

    /// <summary>Asks for a part by its type, to be built or matched to the host's instance later.</summary>
    public void Add(Type type)
    {
        Remember(type);
        _instances.TryAdd(type, null);
    }

    /// <summary>Every part, in the order first asked for: the host's instance, else one built from its type.</summary>
    public IReadOnlyList<TPart> Build() => [.. _order.Select(type => _instances[type] ?? Construct(type))];

    /// <summary>
    /// Notes a type the first time it is asked for, so the catalogue keeps the order they were named in.
    /// </summary>
    private void Remember(Type type)
    {
        if (!_instances.ContainsKey(type))
            _order.Add(type);
    }

    /// <summary>Builds a part from its parameterless constructor, or stops the host saying how to add it.</summary>
    private TPart Construct(Type type)
    {
        if (type.GetConstructor(Type.EmptyTypes) is null)
        {
            var settings = new NeedsItsSettingsHoles(kind, type.Name, add);
            throw new AgentCatalogException(MessageText.Format(BuilderErrorMessage.NeedsItsSettings, settings));
        }

        return (TPart)Activator.CreateInstance(type)!;
    }
}
