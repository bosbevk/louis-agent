using System.Net;
using LouisAgent.Abstractions.Messages;
using LouisAgent.Core.Mcp.Connecting.Checks;
using LouisAgent.Core.Mcp.Credentials;
using LouisAgent.Core.Mcp.Messages;
using LouisAgent.Core.Mcp.Messages.Holes.Connecting;

namespace LouisAgent.Core.Mcp.Connecting;

/// <summary>
/// Lets a server's requests through to its one address and nowhere else, hands every reply back capped, and is the one
/// who says when a message never left.
/// </summary>
/// <remarks>
/// Chain of Responsibility, as .NET's message handlers are: it sits under the HTTP client, so whatever the SDK above
/// it decides to send passes here last, and no setting of the SDK's can go round it.
/// </remarks>
/// <param name="server">The server's name, for a message; its address is never in one.</param>
/// <param name="address">The one address the settings name.</param>
/// <param name="limits">The limits the server keeps to.</param>
/// <param name="clock">The clock a goodbye's limit runs on.</param>
/// <param name="pinCheck">The check the sockets show the server's certificate to, which says what it refused.</param>
/// <param name="network">What sends a request that was let through.</param>
internal sealed class NamedAddressHandler(
    string server,
    Uri address,
    McpServerLimits limits,
    TimeProvider clock,
    CertificatePinCheck pinCheck,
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

        HttpResponseMessage reply = await PassOnAsync(request, cancellationToken);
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

    /// <summary>Sends a goodbye, a message, or the ask for the rest of an answer, each in its own way.</summary>
    private Task<HttpResponseMessage> PassOnAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        if (request.Method == HttpMethod.Delete) return SendGoodbyeAsync(request, cancellationToken);
        if (request.Method == HttpMethod.Post && request.Content is { } message)
            return SendMessageAsync(request, message, cancellationToken);

        return base.SendAsync(request, cancellationToken);
    }

    /// <summary>Sends a message, and says so when it surely never left.</summary>
    /// <exception cref="ServerNotReachedException">No connection was made for it.</exception>
    /// <exception cref="CertificateNotApprovedException">The server's certificate wasn't trusted.</exception>
    private async Task<HttpResponseMessage> SendMessageAsync(HttpRequestMessage request, HttpContent message,
        CancellationToken cancellationToken)
    {
        var watched = new WatchedMessage(message);
        request.Content = watched;
        long refusedBefore = pinCheck.Refusals;
        try
        {
            return await base.SendAsync(request, cancellationToken);
        }
        catch (Exception why) when (!watched.BeganToLeave && IsNoConnection(why))
        {
            if (pinCheck.TryFindRefusedSince(refusedBefore, out CertificatePin? seen))
                throw new CertificateNotApprovedException(server, seen, why);

            throw new ServerNotReachedException(server, why);
        }
    }

    /// <summary>
    /// Whether .NET says that no connection was made: no such name, refused, not made secure, or out of the sockets'
    /// own limit, which alone comes as a cancel with the timeout inside. Any other failure may be one of a connection.
    /// </summary>
    private static bool IsNoConnection(Exception why) => why switch
    {
        HttpRequestException failed => failed.HttpRequestError is HttpRequestError.NameResolutionError
            or HttpRequestError.ConnectionError or HttpRequestError.SecureConnectionError,
        OperationCanceledException { InnerException: TimeoutException } => true,
        _ => false,
    };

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

    /// <summary>
    /// A message as it was given, that knows whether any of it began to leave. One that did may have reached its
    /// server, whatever the failure after it says.
    /// </summary>
    private sealed class WatchedMessage : HttpContent
    {
        private readonly HttpContent _message;
        private volatile bool _beganToLeave;

        /// <summary>Takes a message's place, under the message's own headers.</summary>
        public WatchedMessage(HttpContent message)
        {
            _message = message;
            foreach ((string name, IEnumerable<string> values) in message.Headers)
                Headers.TryAddWithoutValidation(name, values);
        }

        /// <summary>Whether any of it was handed to a connection.</summary>
        public bool BeganToLeave => _beganToLeave;

        /// <inheritdoc/>
        protected override Task SerializeToStreamAsync(Stream stream, TransportContext? context) =>
            SerializeToStreamAsync(stream, context, CancellationToken.None);

        /// <inheritdoc/>
        protected override Task SerializeToStreamAsync(Stream stream, TransportContext? context,
            CancellationToken cancellationToken)
        {
            _beganToLeave = true;
            return _message.CopyToAsync(stream, context, cancellationToken);
        }

        /// <inheritdoc/>
        protected override bool TryComputeLength(out long length)
        {
            length = _message.Headers.ContentLength ?? 0;
            return _message.Headers.ContentLength is not null;
        }

        /// <inheritdoc/>
        protected override void Dispose(bool disposing)
        {
            if (disposing) _message.Dispose();
            base.Dispose(disposing);
        }
    }
}
