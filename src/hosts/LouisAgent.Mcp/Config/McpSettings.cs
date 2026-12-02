using LouisAgent.Abstractions.Settings;
using LouisAgent.Core.Config;

namespace LouisAgent.Mcp.Config;

/// <summary>
/// The MCP server's settings, the <c>Mcp</c> section: its own key, which guards only it over HTTP, and whether it may
/// serve without one. Over stdio neither is read, since the client is a child process on this machine.
/// </summary>
/// <remarks>
/// The options pattern: bound from the host's configuration, so the key comes from user secrets or a vault like every
/// other secret, and is rotated without touching the API's or a peer's.
/// </remarks>
/// <seealso href="https://learn.microsoft.com/dotnet/core/extensions/options">Options pattern in .NET</seealso>
public sealed class McpSettings
{
    /// <summary>The section the settings are read from.</summary>
    public const string Section = "Mcp";

    /// <summary>The key every call to the MCP server over HTTP presents, a secret; blank is none.</summary>
    public string? ApiKey
    {
        get;
        set => field = SettingText.Given(value);
    }

    /// <summary>Whether it may serve over HTTP without a key: required, the default, or off on purpose.</summary>
    public AuthMode Auth { get; set; } = AuthMode.Required;

    /// <summary>
    /// stdio, the default, or http: the transport the server is built for. Read once, before the host's builder is
    /// made, by <c>McpTransportSetting</c>.
    /// </summary>
    public string? Transport
    {
        get;
        set => field = SettingText.Given(value);
    }
}
