using System.Net;
using System.Net.Http.Headers;
using System.Text;
using LouisAgent.Abstractions.Messages;
using LouisAgent.Core.Mcp.Messages;
using LouisAgent.Core.Mcp.Messages.Holes.Connecting.Checks;

namespace LouisAgent.Core.Mcp.Connecting.Checks;

/// <summary>
/// A server refused the token a request carried, with a 401 or a 403, so the request did nothing there and is never
/// sent again. Its words give the server, the status and the server's error code, and never the token or an address.
/// </summary>
/// <param name="server">The server's name.</param>
/// <param name="status">The status it answered.</param>
/// <param name="error">The error code its challenge gave, if it gave a plain one.</param>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0146-a-server-is-trusted-by-its-pin-and-given-a-products-token.md">ADR 0146: a server is trusted by its pin and given a product's token</seealso>
internal sealed class TokenRefusedException(string server, int status, string? error)
    : Exception(TextFor(server, status, error))
{
    /// <summary>The scheme of the challenge whose error code is read.</summary>
    private const string BearerScheme = "Bearer";

    /// <summary>The name of the challenge's parameter that holds its error code.</summary>
    private const string ErrorName = "error";

    /// <summary>Whether a reply refuses the token it was sent with: a 401 or a 403.</summary>
    public static bool IsSaidBy(HttpResponseMessage reply) =>
        reply.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden;

    /// <summary>The refusal a reply gives: its status, and the error code of its Bearer challenge.</summary>
    public static TokenRefusedException Of(string server, HttpResponseMessage reply) =>
        new(server, (int)reply.StatusCode, ErrorCodeOf(reply.Headers.WwwAuthenticate));

    /// <summary>
    /// The error code of the first Bearer challenge that gives a plain one: letters, digits, dashes, dots and
    /// underscores, since it is the server's own text and goes into a log.
    /// </summary>
    private static string? ErrorCodeOf(IEnumerable<AuthenticationHeaderValue> challenges) =>
        challenges
            .Where(challenge => string.Equals(challenge.Scheme, BearerScheme, StringComparison.OrdinalIgnoreCase))
            .Select(challenge => ParameterOf(challenge.Parameter ?? "", ErrorName))
            .FirstOrDefault(code => code is { Length: > 0 } && code.All(IsPlain));

    /// <summary>Whether a character of an error code may go into a log as it is.</summary>
    private static bool IsPlain(char character) =>
        char.IsAsciiLetterOrDigit(character) || character is '_' or '-' or '.';

    /// <summary>
    /// The value of the named parameter in a challenge's <c>name=value, name="value"</c> list, if it is there.
    /// </summary>
    private static string? ParameterOf(string parameters, string name)
    {
        int at = 0;
        while (at < parameters.Length)
        {
            int equals = parameters.IndexOf('=', at);
            if (equals < 0) return null;

            string found = parameters[at..equals].Trim(' ', ',');
            (string value, at) = ValueAt(parameters, equals + 1);
            if (string.Equals(found, name, StringComparison.OrdinalIgnoreCase)) return value;
        }

        return null;
    }

    /// <summary>A parameter's value from where it starts, quoted or not, and where the text after it starts.</summary>
    private static (string Value, int Next) ValueAt(string parameters, int start)
    {
        if (start >= parameters.Length || parameters[start] != '"')
        {
            int comma = parameters.IndexOf(',', start);
            int end = comma < 0 ? parameters.Length : comma;
            return (parameters[start..end].Trim(), end);
        }

        // A quoted value runs to the next quote that no backslash escapes, a comma inside it included.
        var value = new StringBuilder();
        int index = start + 1;
        for (; index < parameters.Length && parameters[index] != '"'; index++)
        {
            if (parameters[index] == '\\' && index + 1 < parameters.Length) index++;
            value.Append(parameters[index]);
        }

        return (value.ToString(), index + 1);
    }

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
