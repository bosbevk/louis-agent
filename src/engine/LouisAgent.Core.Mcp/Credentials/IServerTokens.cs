namespace LouisAgent.Core.Mcp.Credentials;

/// <summary>
/// Where a product's tokens for the servers come from. A product registers one in the host's services, and it is asked
/// on every request to a server the settings mark as carrying a token, and never for any other.
/// </summary>
/// <remarks>
/// Strategy. How a product gets a token (a token server, a device's pairing, a file) is the product's, and changes
/// from one product to the next; the framework only asks, each time, and never keeps what it is given. Without the
/// seam the framework would have to run OAuth itself, which it never does.
/// </remarks>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0146-a-server-is-trusted-by-its-pin-and-given-a-products-token.md">ADR 0146: a server is trusted by its pin and given a product's token</seealso>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0137-a-host-composes-through-one-builder.md">ADR 0137: a host composes through one builder</seealso>
public interface IServerTokens
{
    /// <summary>
    /// The token for one request to this server, or none, and then nothing is sent. It is asked again for the next
    /// request, so a token that has run out can be replaced.
    /// </summary>
    /// <param name="server">The server's name, as the settings name it.</param>
    /// <param name="cancellationToken">Ends the wait when the call's time is up.</param>
    ValueTask<BearerToken?> TokenForAsync(string server, CancellationToken cancellationToken);

    /// <summary>The server refused a token this source gave, so the next one should be fresh.</summary>
    /// <param name="server">The server's name, as the settings name it.</param>
    void OnRefused(string server);
}
