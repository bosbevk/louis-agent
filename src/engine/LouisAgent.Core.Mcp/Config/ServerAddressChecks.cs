using LouisAgent.Abstractions.Messages;
using LouisAgent.Core.Guardrails.Auth;
using LouisAgent.Core.Mcp.Messages;
using LouisAgent.Core.Mcp.Messages.Holes.Settings.Servers;

namespace LouisAgent.Core.Mcp.Config;

/// <summary>
/// Checks one server's address: it is set, a whole http or https address, carries no user or password, and is plain
/// http only to this machine. No message holds the address, which may carry a secret.
/// </summary>
internal static class ServerAddressChecks
{
    /// <summary>Every check that fails for this server's address, each naming its key.</summary>
    public static List<string> FindFailures(string server, string? address)
    {
        string key = McpServersOptions.KeyOf(server, nameof(McpServerOptions.Address));
        if (address is null)
        {
            var missing = new AddressMissingHoles(key);
            return [MessageText.Format(McpServersErrorMessage.AddressMissing, missing)];
        }

        if (!Uri.TryCreate(address, UriKind.Absolute, out Uri? uri) ||
            (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
        {
            var notWeb = new AddressNotWebHoles(key);
            return [MessageText.Format(McpServersErrorMessage.AddressNotWeb, notWeb)];
        }

        List<string> failures = [];
        if (uri.UserInfo.Length > 0)
        {
            var holdsUser = new AddressHoldsUserHoles(key);
            failures.Add(MessageText.Format(McpServersErrorMessage.AddressHoldsUser, holdsUser));
        }

        if (uri.Scheme == Uri.UriSchemeHttp && !IsThisMachine(uri))
        {
            var elsewhere = new AddressPlainHttpElsewhereHoles(key);
            failures.Add(MessageText.Format(McpServersErrorMessage.AddressPlainHttpElsewhere, elsewhere));
        }

        return failures;
    }

    /// <summary>
    /// Whether the address is a whole one at plain http, which carries no certificate and shields no token.
    /// </summary>
    public static bool IsPlainHttp(string? address) =>
        Uri.TryCreate(address, UriKind.Absolute, out Uri? uri) && uri.Scheme == Uri.UriSchemeHttp;

    /// <summary>
    /// Whether the address names this machine itself, as <c>localhost</c> (with or without its closing dot) or a
    /// loopback address; a name that only resolves there is not enough.
    /// </summary>
    private static bool IsThisMachine(Uri uri)
    {
        string host = uri.DnsSafeHost;
        string withoutClosingDot = host.EndsWith('.') ? host[..^1] : host;
        return ThisMachine.IsHost(withoutClosingDot);
    }
}
