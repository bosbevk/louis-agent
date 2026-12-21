using System.Net.Http.Headers;
using System.Text;

namespace LouisAgent.Core.Mcp.Connecting.Checks.Challenges;

/// <summary>
/// Reads what a server's <c>WWW-Authenticate</c> header says of a refused token. The text is the server's, so only
/// an error code RFC 6750 names comes out of it.
/// </summary>
internal static class BearerChallenge
{
    /// <summary>The scheme of the challenge whose error code is read.</summary>
    private const string BearerScheme = "Bearer";

    /// <summary>The name of the challenge's parameter that holds its error code.</summary>
    private const string ErrorName = "error";

    /// <summary>
    /// The error codes RFC 6750 names for a Bearer challenge, the only ones that are not the server's own text.
    /// </summary>
    private static readonly string[] KnownCodes = ["invalid_request", "invalid_token", "insufficient_scope"];

    /// <summary>
    /// The error code of the first Bearer challenge that gives one of RFC 6750's. A challenge with none, or any other,
    /// gives nothing, so no text of the server's reaches a log.
    /// </summary>
    public static string? ErrorCodeOf(IEnumerable<AuthenticationHeaderValue> challenges) =>
        challenges
            .Where(challenge => string.Equals(challenge.Scheme, BearerScheme, StringComparison.OrdinalIgnoreCase))
            .Select(challenge => ParameterOf(challenge.Parameter ?? "", ErrorName))
            .FirstOrDefault(code => code is not null && KnownCodes.Contains(code));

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
}
