using System.Net;
using LouisAgent.Abstractions.Messages;
using LouisAgent.Core.Mcp.Connecting.Checks.Challenges;
using LouisAgent.Core.Mcp.Messages;
using LouisAgent.Core.Mcp.Messages.Holes.Connecting.Checks;

namespace LouisAgent.Core.Mcp.Connecting.Checks;

/// <summary>
/// A server refused the token a request carried, with a 401 or a 403, so the request did nothing there and is never
/// sent again. Its words give the server, the status and the server's error code, and never the token or an address.
/// </summary>
/// <param name="server">The server's name.</param>
/// <param name="status">The status it answered.</param>
/// <param name="error">The error code its challenge gave, if it gave one RFC 6750 names.</param>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0146-a-server-is-trusted-by-its-pin-and-given-a-products-token.md">ADR 0146: a server is trusted by its pin and given a product's token</seealso>
internal sealed class TokenRefusedException(string server, int status, string? error)
    : Exception(TextFor(server, status, error))
{
    /// <summary>Whether a reply refuses the token it was sent with: a 401 or a 403.</summary>
    public static bool IsSaidBy(HttpResponseMessage reply) =>
        reply.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden;

    /// <summary>The refusal a reply gives: its status, and the error code of its Bearer challenge.</summary>
    public static TokenRefusedException Of(string server, HttpResponseMessage reply) =>
        new(server, (int)reply.StatusCode, BearerChallenge.ErrorCodeOf(reply.Headers.WwwAuthenticate));

    /// <summary>The words for it: the server, the status, and the error code when there is one.</summary>
    private static string TextFor(string server, int status, string? error)
    {
        if (error is null)
        {
            var unexplained = new TokenRefusedWithoutErrorCodeHoles(server, status);
            return MessageText.Format(McpCredentialsErrorMessage.TokenRefusedWithoutErrorCode, unexplained);
        }

        var refused = new TokenRefusedHoles(server, status, error);
        return MessageText.Format(McpCredentialsErrorMessage.TokenRefused, refused);
    }
}
