using System.Net.Http.Headers;
using LouisAgent.Core.Mcp.Credentials;
using LouisAgent.Core.Mcp.Messages;

namespace LouisAgent.Core.Mcp.Connecting.Checks;

/// <summary>
/// Puts a product's token on every request to a server that carries one, asked for that request and never kept. With
/// no token to give, or only plain http to send it over, nothing is sent; a token the server refuses ends the request.
/// </summary>
/// <remarks>
/// Chain of Responsibility, as .NET's message handlers are: it sits under the address check, so a request to another
/// address is refused before the product is asked, and every request the SDK sends, its goodbye too, passes here.
/// </remarks>
/// <param name="server">The server's name, which the product is asked by and a message calls it by.</param>
/// <param name="tokens">The product's source of tokens.</param>
/// <param name="limits">The limits the server keeps to: the product is waited for no longer than a connection.</param>
/// <param name="clock">The clock that wait runs on.</param>
/// <param name="network">What sends a request that carries its token.</param>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0146-a-server-is-trusted-by-its-pin-and-given-a-products-token.md">ADR 0146: a server is trusted by its pin and given a product's token</seealso>
internal sealed class ServerTokenHandler(
    string server,
    IServerTokens tokens,
    McpServerLimits limits,
    TimeProvider clock,
    HttpMessageHandler network) : DelegatingHandler(network)
{
    /// <summary>The scheme of the Authorization header a token goes in.</summary>
    private const string Scheme = "Bearer";

    /// <summary>Sends the request with a token the product gave for it.</summary>
    /// <exception cref="TokenNotGivenException">
    /// There was no token to send, or only plain http to send it over.
    /// </exception>
    /// <exception cref="TokenRefusedException">The server refused the token, with a 401 or a 403.</exception>
    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,
        CancellationToken cancellationToken)
    {
        // A token goes only over https, whatever let the address through, and none is asked for that couldn't go.
        if (request.RequestUri?.Scheme != Uri.UriSchemeHttps)
            throw new TokenNotGivenException(server, McpCredentialsErrorMessage.TokenNotGivenOverPlainHttp);

        BearerToken token = await AskAsync(cancellationToken);
        request.Headers.Authorization = new AuthenticationHeaderValue(Scheme, token.Value);
        HttpResponseMessage reply = await base.SendAsync(request, cancellationToken);
        if (!TokenRefusedException.IsSaidBy(reply)) return reply;

        // A refusal ends the request here, never sent again, and the product hears of it once.
        var refused = TokenRefusedException.Of(server, reply);
        reply.Dispose();
        TellTheProduct();
        throw refused;
    }

    /// <summary>
    /// Tells the product its token was refused, so its next one may be fresh. A product that fails at it changes
    /// nothing of how the request ended.
    /// </summary>
    private void TellTheProduct()
    {
        try
        {
            tokens.OnRefused(server);
        }
        catch (Exception)
        {
            // The request ended as refused whatever the product does with the news.
        }
    }

    /// <summary>
    /// Refuses a request sent without awaiting: nothing sends one, and the product is asked by awaiting.
    /// </summary>
    protected override HttpResponseMessage Send(HttpRequestMessage request, CancellationToken cancellationToken) =>
        throw new NotSupportedException();

    /// <summary>The token the product gives for this request, if a header can carry it.</summary>
    /// <exception cref="TokenNotGivenException">
    /// The product failed, was too slow, gave none, or gave one unfit.
    /// </exception>
    private async Task<BearerToken> AskAsync(CancellationToken cancellationToken)
    {
        // No longer than a connection may take, which the call's own limit outlasts, so a product too slow is told as
        // a request that never left, and waited for no longer even when it doesn't listen to its stop.
        using var limit = new CancellationTokenSource(limits.ConnectTimeout, clock);
        using var stop = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, limit.Token);
        BearerToken? token;
        try
        {
            token = await tokens.TokenForAsync(server, stop.Token).AsTask().WaitAsync(stop.Token);
        }
        catch (Exception)
        {
            // Every end is a token not given, a stop too: this token holds the connection's limits as well as the
            // caller, so here they are the same, and the layers above turn the caller's own stop into a cancel.
            // The product's own failure is not kept: its words are the product's, and may hold the token.
            McpCredentialsErrorMessage reason = stop.IsCancellationRequested
                ? McpCredentialsErrorMessage.TokenSourceTookTooLong
                : McpCredentialsErrorMessage.TokenSourceFailed;
            throw new TokenNotGivenException(server, reason);
        }

        if (token is null) throw new TokenNotGivenException(server, McpCredentialsErrorMessage.TokenSourceGaveNone);

        // Before the header is built, which would refuse a line break as a failure that may have left.
        if (!token.FitsAHeader)
            throw new TokenNotGivenException(server, McpCredentialsErrorMessage.TokenUnfitForAHeader);

        return token;
    }
}
