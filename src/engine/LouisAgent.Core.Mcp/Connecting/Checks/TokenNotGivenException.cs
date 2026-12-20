using LouisAgent.Abstractions.Messages;
using LouisAgent.Core.Mcp.Messages;
using LouisAgent.Core.Mcp.Messages.Holes.Connecting.Checks;

namespace LouisAgent.Core.Mcp.Connecting.Checks;

/// <summary>
/// A request to a server that carries a token had none to carry, so it was never sent and the tool didn't run. Its
/// words give the server and why, and never a token.
/// </summary>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0146-a-server-is-trusted-by-its-pin-and-given-a-products-token.md">ADR 0146: a server is trusted by its pin and given a product's token</seealso>
internal sealed class TokenNotGivenException : Exception
{
    /// <summary>A request this server was given no token for, for this reason.</summary>
    public TokenNotGivenException(string server, McpCredentialsErrorMessage reason)
        : base(TextFor(server, reason))
    {
    }

    /// <summary>A request this server was given no token for, since asking for one failed this way.</summary>
    public TokenNotGivenException(string server, McpCredentialsErrorMessage reason, Exception why)
        : base(TextFor(server, reason), why)
    {
    }

    /// <summary>The words for it: the server, and the reason in words of its own.</summary>
    private static string TextFor(string server, McpCredentialsErrorMessage reason)
    {
        var notGiven = new TokenNotGivenHoles(server, MessageText.Format(reason));
        return MessageText.Format(McpCredentialsErrorMessage.TokenNotGiven, notGiven);
    }
}
