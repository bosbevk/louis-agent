using LouisAgent.Abstractions.Measures;

namespace LouisAgent.Core.Mcp;

/// <summary>
/// How long and how much a server may take, the host's <c>McpServers:Limits</c> section: connecting, listing, one
/// call, how often a silent server is asked again and an answering one listed again, and how large a reply may be.
/// </summary>
/// <remarks>
/// The one place these defaults stand: whoever needs a limit takes this object as a required parameter and reads it
/// where it is used.
/// </remarks>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0139-a-hosts-settings-are-options-appsettings-their-defaults.md">ADR 0139: a host's settings are options, appsettings their defaults</seealso>
public sealed class McpServerLimits
{
    /// <summary>The section the limits are read from.</summary>
    public const string Section = $"{McpServersOptions.Section}:Limits";

    /// <summary>How long making a connection to a server may take.</summary>
    public TimeSpan ConnectTimeout { get; set; } = TimeSpan.FromSeconds(5);

    /// <summary>How long asking a server for its list of tools may take, whole.</summary>
    public TimeSpan ListTimeout { get; set; } = TimeSpan.FromSeconds(10);

    /// <summary>How long one call to a server's tool may take before the wait is ended.</summary>
    public TimeSpan CallTimeout { get; set; } = TimeSpan.FromSeconds(30);

    /// <summary>How long a server that didn't answer is left alone before it is asked again.</summary>
    public TimeSpan AskAgainEvery { get; set; } = TimeSpan.FromSeconds(30);

    /// <summary>How long a server that answered is left alone before its list is read again.</summary>
    public TimeSpan ListAgainEvery { get; set; } = TimeSpan.FromMinutes(5);

    /// <summary>The most bytes one reply from a server may hold: 1 MB.</summary>
    public long ReplyBytes { get; set; } = ByteSize.Megabyte;

    /// <summary>The most links of a server one chat keeps to read; a newer one pushes out the oldest.</summary>
    public int LinksKept { get; set; } = 64;

    /// <summary>How long a link is kept to be read before it is forgotten.</summary>
    public TimeSpan LinksLastFor { get; set; } = TimeSpan.FromMinutes(15);
}
