namespace LouisAgent.Core.Mcp.Credentials;

/// <summary>
/// A token a product hands over for one request to a server, to go in its Authorization header. It never shows its
/// text: printed, put in a message or written as JSON, a token is only its type's name.
/// </summary>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0146-a-server-is-trusted-by-its-pin-and-given-a-products-token.md">ADR 0146: a server is trusted by its pin and given a product's token</seealso>
public sealed record BearerToken
{
    /// <summary>A token with this text.</summary>
    public BearerToken(string value)
    {
        ArgumentNullException.ThrowIfNull(value);
        Value = value;
    }

    // Internal, so the record's printed members, and a writer of JSON, never see it.
    /// <summary>The token's text, read only by the framework to send it.</summary>
    internal string Value { get; }

    /// <summary>
    /// Whether a header can carry it as it is: some text, and nothing but ASCII's visible characters, so no space and
    /// no line break.
    /// </summary>
    internal bool FitsAHeader => Value.Length > 0 && Value.All(character => character is >= '!' and <= '~');
}
