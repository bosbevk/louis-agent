using LouisAgent.Abstractions.Messages;
using LouisAgent.Core.Mcp.Messages;
using LouisAgent.Core.Mcp.Messages.Holes.Connecting;

namespace LouisAgent.Core.Mcp.Connecting;

/// <summary>
/// Lets a server's requests through to its one address and nowhere else, and hands every reply back capped.
/// </summary>
/// <remarks>
/// Chain of Responsibility, as .NET's message handlers are: it sits under the HTTP client, so whatever the SDK above
/// it decides to send passes here last, and no setting of the SDK's can go round it.
/// </remarks>
/// <param name="server">The server's name, for a message; its address is never in one.</param>
/// <param name="address">The one address the settings name.</param>
/// <param name="limits">The limits the server keeps to.</param>
/// <param name="clock">The clock a goodbye's limit runs on.</param>
/// <param name="network">What sends a request that was let through.</param>
internal sealed class NamedAddressHandler(
    string server,
    Uri address,
    McpServerLimits limits,
    TimeProvider clock,
    HttpMessageHandler network) : DelegatingHandler(network)
{
    /// <summary>Sends a request to the named address, and refuses any other before it leaves.</summary>
    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,
        CancellationToken cancellationToken)
    {
        if (!IsNamedAddress(request.RequestUri))
        {
            var other = new OtherAddressRefusedHoles(server);
            throw new InvalidOperationException(MessageText.Format(McpServersErrorMessage.OtherAddressRefused, other));
        }

        HttpResponseMessage reply = request.Method == HttpMethod.Delete
            ? await SendGoodbyeAsync(request, cancellationToken)
            : await base.SendAsync(request, cancellationToken);
        reply.Content = await CapAsync(reply.Content, cancellationToken);
        return reply;
    }

    /// <summary>Refuses a request sent without awaiting: nothing sends one, and it would pass the check by.</summary>
    protected override HttpResponseMessage Send(HttpRequestMessage request, CancellationToken cancellationToken) =>
        throw new NotSupportedException();

    /// <summary>
    /// Whether this is the named address, whole: its scheme, host, port, path and query, and no user. The SDK sends a
    /// message, the rest of an answer and a session's goodbye all to it, so nothing it needs is refused.
    /// </summary>
    private bool IsNamedAddress(Uri? asked) =>
        string.Equals(asked?.AbsoluteUri, address.AbsoluteUri, StringComparison.Ordinal);

    /// <summary>Ends a session, and waits for the answer no longer than a connection may take.</summary>
    private async Task<HttpResponseMessage> SendGoodbyeAsync(HttpRequestMessage goodbye,
        CancellationToken cancellationToken)
    {
        // The SDK sends this one with no limit and waits for it, so a server gone quiet would hold its client for ever.
        using var limit = new CancellationTokenSource(limits.ConnectTimeout, clock);
        using var stop = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, limit.Token);
        return await base.SendAsync(goodbye, stop.Token);
    }

    /// <summary>The same content behind the cap, without the length the server says it has.</summary>
    private async Task<HttpContent> CapAsync(HttpContent content, CancellationToken cancellationToken)
    {
        Stream reply = await content.ReadAsStreamAsync(cancellationToken);
        var capped = new StreamContent(new CappedReply(reply, server, limits));
        foreach ((string name, IEnumerable<string> values) in content.Headers)
            capped.Headers.TryAddWithoutValidation(name, values);

        // .NET makes room for the length a reply says it has, so one nobody has counted is left out.
        capped.Headers.ContentLength = null;
        return capped;
    }
}
