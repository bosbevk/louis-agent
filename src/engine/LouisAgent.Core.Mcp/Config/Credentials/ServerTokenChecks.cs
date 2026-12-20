using LouisAgent.Abstractions.Messages;
using LouisAgent.Core.Mcp.Credentials;
using LouisAgent.Core.Mcp.Messages;
using LouisAgent.Core.Mcp.Messages.Holes.Settings.Credentials;
using Microsoft.Extensions.Options;

namespace LouisAgent.Core.Mcp.Config.Credentials;

/// <summary>
/// Stops the start of a host whose server is marked as carrying a token but has no source of tokens registered or an
/// address that is plain http, naming each such server's key at once. A server that isn't marked is never asked about.
/// </summary>
/// <remarks>
/// Microsoft's options pattern, beside <see cref="McpServersChecks"/>: it needs the host's services, which exist only
/// once the host is built, and a product registers its source there, so it can't run while the settings are read.
/// </remarks>
/// <param name="tokens">The product's source of tokens, or none when it registered none.</param>
/// <seealso href="https://learn.microsoft.com/dotnet/core/extensions/options">Options pattern in .NET</seealso>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0146-a-server-is-trusted-by-its-pin-and-given-a-products-token.md">ADR 0146: a server is trusted by its pin and given a product's token</seealso>
internal sealed class ServerTokenChecks(IServerTokens? tokens = null) : IValidateOptions<McpServersOptions>
{
    /// <summary>The refusal of each marked server that can't carry a token, none when every one can.</summary>
    public ValidateOptionsResult Validate(string? name, McpServersOptions options)
    {
        List<string> failures =
        [
            .. options.Servers
                .Where(server => server.Value.CarriesToken)
                .SelectMany(server => FindFailures(server.Key, server.Value))
        ];
        return failures.Count == 0 ? ValidateOptionsResult.Success : ValidateOptionsResult.Fail(failures);
    }

    /// <summary>Every check that fails for one marked server, each naming its key.</summary>
    private List<string> FindFailures(string server, McpServerOptions settings)
    {
        List<string> failures = [];
        string key = McpServersOptions.KeyOf(server, nameof(McpServerOptions.CarriesToken));
        if (tokens is null)
        {
            var missing = new TokenSourceMissingHoles(key);
            failures.Add(MessageText.Format(McpCredentialsErrorMessage.TokenSourceMissing, missing));
        }

        if (ServerAddressChecks.IsPlainHttp(settings.Address))
        {
            var plain = new TokenOnPlainHttpHoles(key);
            failures.Add(MessageText.Format(McpCredentialsErrorMessage.TokenOnPlainHttp, plain));
        }

        return failures;
    }
}
