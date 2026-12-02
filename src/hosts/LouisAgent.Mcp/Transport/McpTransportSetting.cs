using LouisAgent.Abstractions.Messages;
using LouisAgent.Choices;
using LouisAgent.Mcp.Config;
using LouisAgent.Mcp.Messages;
using LouisAgent.Mcp.Messages.Holes;
using Microsoft.Extensions.Hosting;

namespace LouisAgent.Mcp.Transport;

/// <summary>
/// Reads <c>Mcp:Transport</c> once, where it enters: the text becomes an enum at the edge, so the server switches on it
/// and never compares strings again. The transport picks the host's builder, so it is read ahead of that builder.
/// </summary>
/// <remarks>
/// "Parse, don't validate" (Alexis King). The read ahead goes through a builder made only to read it, with .NET's
/// default sources in their own order (appsettings, the environment's, user secrets in Development, the environment,
/// the command line), the same as the builder about to be made, so the two can never disagree on the transport.
/// </remarks>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0024-choices-are-enums.md">ADR 0024: choices are enums</seealso>
/// <seealso href="https://lexi-lambda.github.io/blog/2019/11/05/parse-don-t-validate/">Parse, don't validate</seealso>
public static class McpTransportSetting
{
    /// <summary>The setting's key.</summary>
    public const string Key = $"{McpSettings.Section}:{nameof(McpSettings.Transport)}";

    /// <summary>The transport the host's configuration names, read before the host's builder is made.</summary>
    public static McpTransport From(string[] args)
    {
        // A builder made only to read the setting, then let go with the files its configuration watches.
        using var configuration = Host.CreateApplicationBuilder(args).Configuration;
        return Parse(configuration[Key]);
    }

    /// <summary>
    /// Unset is <see cref="McpTransport.Stdio"/>; a value that names nothing stops start-up, never a quiet stdio.
    /// </summary>
    public static McpTransport Parse(string? setting)
    {
        if (SettingChoice.TryParse(setting, out McpTransport? transport)) return transport ?? McpTransport.Stdio;

        string supported = string.Join(" or ", SettingChoice.Names<McpTransport>());
        var unknown = new UnknownMcpTransportHoles(setting?.Trim(), supported);
        throw new ArgumentException(MessageText.Format(McpErrorMessage.UnknownMcpTransport, unknown));
    }
}
