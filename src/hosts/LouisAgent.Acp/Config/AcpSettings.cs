using LouisAgent.Abstractions.Settings;

namespace LouisAgent.Acp.Config;

/// <summary>
/// The ACP server's settings, the host's <c>Acp</c> section: how a path Rider sends from Windows is found inside a
/// container.
/// </summary>
/// <seealso href="https://learn.microsoft.com/dotnet/core/extensions/options">Options pattern in .NET</seealso>
public sealed class AcpSettings
{
    /// <summary>The section the settings are read from.</summary>
    public const string Section = "Acp";

    /// <summary>
    /// Where the IDE's folders are mounted, as <c>C:\Users\you\RiderProjects=/repositories</c>, several split by
    /// commas; none, a path is looked for under the mount roots.
    /// </summary>
    public string? MountMappings
    {
        get;
        set => field = SettingText.Given(value);
    }
}
