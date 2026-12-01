namespace LouisAgent.Composition.Packs.Settings;

/// <summary>
/// A pack's settings: an options type that names the section of the host's configuration it is read from, such as
/// <c>Packs:Docs</c>. A pack takes it in its constructor, and the builder binds it from that section and checks its
/// ranges before the pack is made, so the program names none of a pack's settings.
/// </summary>
/// <remarks>
/// A static abstract member, so the section is checked by the compiler on the type itself, with no attribute to
/// forget and no instance needed to ask. Its values carry the data annotations' attributes, <c>[Range]</c> and
/// <c>[Required]</c>, which the builder checks, so a pack references nothing but this library.
/// </remarks>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0137-a-host-composes-through-one-builder.md">ADR 0137: a host composes through one builder</seealso>
public interface IPackOptions
{
    /// <summary>The section of the host's configuration the settings are read from.</summary>
    static abstract string Section { get; }
}
