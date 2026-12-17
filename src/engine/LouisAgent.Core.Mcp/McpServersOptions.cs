namespace LouisAgent.Core.Mcp;

/// <summary>
/// The servers a host names, the host's <c>McpServers</c> section: each under the name its tools carry, with its
/// address, its tools and its hash.
/// </summary>
/// <seealso href="https://learn.microsoft.com/dotnet/core/extensions/options">Options pattern in .NET</seealso>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0139-a-hosts-settings-are-options-appsettings-their-defaults.md">ADR 0139: a host's settings are options, appsettings their defaults</seealso>
public sealed class McpServersOptions
{
    /// <summary>The section the settings are read from.</summary>
    public const string Section = "McpServers";

    /// <summary>The servers, by the name each one's tools carry.</summary>
    public Dictionary<string, McpServerOptions> Servers { get; set; } = [];

    /// <summary>The key a person sets for one server's setting, as <c>McpServers:Servers:gate:Address</c>.</summary>
    public static string KeyOf(string server, string setting) => $"{Section}:{nameof(Servers)}:{server}:{setting}";

    /// <summary>The key of one server itself, as <c>McpServers:Servers:gate</c>.</summary>
    public static string KeyOf(string server) => $"{Section}:{nameof(Servers)}:{server}";
}
