namespace LouisAgent.Abstractions.Packs.Settings;

/// <summary>
/// A pack's settings: an options type that names the section of the host's configuration it is read from, such as
/// <c>Packs:Docs</c>. A pack takes it in its constructor, and the builder binds it from that section and checks its
/// ranges before the pack is made, so the program names none of a pack's settings. A settings type names itself:
/// <c>DocsOptions : IPackOptions&lt;DocsOptions&gt;</c>.
/// </summary>
/// <remarks>
/// A self-typed interface, as .NET's generic math declares its static abstract members. The section is a static
/// abstract member, so the compiler checks it on the type itself, with no attribute to forget and no instance
/// needed to ask. The constraint on <typeparamref name="TSelf"/> holds what binding needs: a class with a public
/// parameterless constructor, the init properties with defaults that ADR 0040 asks of an options type, so a struct
/// or a type that only takes values doesn't compile. Its values carry the data annotations' attributes,
/// <c>[Range]</c> and <c>[Required]</c>, which the builder checks, so a pack references nothing but this library.
/// </remarks>
/// <typeparam name="TSelf">The settings type itself.</typeparam>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0137-a-host-composes-through-one-builder.md">ADR 0137: a host composes through one builder</seealso>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0040-records-for-values-classes-for-things.md">ADR 0040: records for values, classes for things</seealso>
public interface IPackOptions<TSelf> where TSelf : class, IPackOptions<TSelf>, new()
{
    /// <summary>The section of the host's configuration the settings are read from.</summary>
    static abstract string Section { get; }
}
