using LouisAgent.Abstractions.Messages;
using LouisAgent.Core.Mcp.Credentials;
using LouisAgent.Core.Mcp.Messages;
using LouisAgent.Core.Mcp.Messages.Holes.Connecting.Checks;

namespace LouisAgent.Core.Mcp.Connecting.Checks;

/// <summary>
/// A server's certificate wasn't trusted, so no connection was made and nothing was sent. It names the pin of the key
/// the server showed, ready to copy, and the setting to write it in, and never the server's address.
/// </summary>
/// <param name="server">The server's name in the settings.</param>
/// <param name="seen">The pin of the key it showed.</param>
/// <param name="why">.NET's own failure, which holds the address.</param>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0146-a-server-is-trusted-by-its-pin-and-given-a-products-token.md">ADR 0146: a server is trusted by its pin and given a product's token</seealso>
internal sealed class CertificateNotApprovedException(string server, CertificatePin seen, Exception why)
    : Exception(TextFor(server, seen), why)
{
    /// <summary>What it says, in words that hold no address.</summary>
    private static string TextFor(string server, CertificatePin seen)
    {
        string key = McpServersOptions.KeyOf(server, nameof(McpServerOptions.Pins));
        var notApproved = new CertificateNotApprovedHoles(server, seen.Value, key);
        return MessageText.Format(McpCredentialsErrorMessage.CertificateNotApproved, notApproved);
    }
}
