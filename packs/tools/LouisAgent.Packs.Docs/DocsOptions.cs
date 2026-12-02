using LouisAgent.Abstractions.Packs.Settings;
using LouisAgent.Abstractions.Settings;

namespace LouisAgent.Packs.Docs;

/// <summary>
/// The docs pack's one setting, read from the host's <c>Packs:Docs</c> section: where the docs are. Unset, the pack
/// stays off.
/// </summary>
/// <remarks>
/// A pack's settings type: the builder binds it from its section when the pack is asked for by its type, and a blank
/// value counts as none.
/// </remarks>
public sealed class DocsOptions : IPackOptions<DocsOptions>
{
    private string? _root;

    /// <summary>The section the settings are read from.</summary>
    public static string Section => "Packs:Docs";

    /// <summary>The setting's key, which the toolset reports as missing while it is unset.</summary>
    public const string RootSetting = "Packs:Docs:Root";

    /// <summary>
    /// The folder the docs are under, which the tools never leave; on the PC the repo's docs, in the image the copy it
    /// carries.
    /// </summary>
    public string? Root
    {
        get => _root;
        set => _root = SettingText.Given(value);
    }
}
