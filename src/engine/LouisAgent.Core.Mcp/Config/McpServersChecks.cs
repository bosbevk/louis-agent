using LouisAgent.Abstractions.Messages;
using LouisAgent.Core.Mcp.Config.Credentials;
using LouisAgent.Core.Mcp.Messages;
using LouisAgent.Core.Mcp.Messages.Holes.Settings.Servers;
using Microsoft.Extensions.Options;

namespace LouisAgent.Core.Mcp.Config;

/// <summary>
/// Checks the servers' settings before anything starts, and reports every mistake at once, each naming its full key as
/// a person sets it. A server with no hash is no mistake: it only stays off.
/// </summary>
/// <remarks>
/// Microsoft's options pattern: the servers are the checked options, and the limits, a section of their own, are given
/// as options too, so both are read where they are bound (ADR 0139).
/// </remarks>
/// <param name="limits">The limits the servers keep to, which are checked beside the servers.</param>
/// <seealso href="https://learn.microsoft.com/dotnet/core/extensions/options">Options pattern in .NET</seealso>
internal sealed class McpServersChecks(IOptions<McpServerLimits> limits) : IValidateOptions<McpServersOptions>
{
    /// <summary>Every check that fails for the servers and the limits, each naming its key.</summary>
    public ValidateOptionsResult Validate(string? name, McpServersOptions options)
    {
        List<string> failures = [];
        foreach ((string server, McpServerOptions settings) in options.Servers)
            failures.AddRange(FindServerFailures(server, settings));

        failures.AddRange(ServerLimitChecks.FindFailures(limits.Value));
        return failures.Count == 0 ? ValidateOptionsResult.Success : ValidateOptionsResult.Fail(failures);
    }

    /// <summary>Every check that fails for one server: its name, its address and its tools.</summary>
    private static List<string> FindServerFailures(string server, McpServerOptions settings)
    {
        List<string> failures = [];
        if (!ServerToolName.IsServerName(server))
        {
            var refused = new ServerNameRefusedHoles(McpServersOptions.KeyOf(server));
            failures.Add(MessageText.Format(McpServersErrorMessage.ServerNameRefused, refused));
        }

        failures.AddRange(ServerAddressChecks.FindFailures(server, settings.Address));
        failures.AddRange(ServerToolChecks.FindFailures(server, settings));
        failures.AddRange(ServerPinChecks.FindFailures(server, settings));
        return failures;
    }
}
