using System.Net;
using System.Net.Http.Json;
using LouisAgent.Core.Mcp.Connecting;
using LouisAgent.Core.Mcp.Connecting.Checks;
using Microsoft.Extensions.Time.Testing;

namespace LouisAgent.Core.Mcp.Tests.Connecting;

/// <summary>
/// The handler under a server's HTTP client lets a request through only to the one address it was given, and hands
/// back a reply that counts what is read, whatever length it says it has.
/// </summary>
public class NamedAddressHandlerTests
{
    /// <summary>The one address, with a query, which is part of it.</summary>
    private static readonly Uri Named = new("http://127.0.0.1:5100/mcp?house=3");

    /// <summary>A request to the address goes through, whichever verb it has.</summary>
    [TestCase("POST")]
    [TestCase("GET")]
    [TestCase("DELETE")]
    public async Task TheNamedAddress_IsLetThrough(string verb)
    {
        var sent = new StubHandler(_ => new HttpResponseMessage(HttpStatusCode.Accepted));
        using HttpMessageInvoker sender = Over(sent);
        using var request = new HttpRequestMessage(new HttpMethod(verb), Named);

        using HttpResponseMessage reply = await sender.SendAsync(request, CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(reply.StatusCode, Is.EqualTo(HttpStatusCode.Accepted));
            Assert.That(sent.Requests, Has.Count.EqualTo(1));
        });
    }

    /// <summary>Anything else about the address is another address: refused before it leaves, naming none.</summary>
    [TestCase("https://127.0.0.1:5100/mcp?house=3", TestName = "AnotherScheme_IsRefused")]
    [TestCase("http://localhost:5100/mcp?house=3", TestName = "AnotherHost_IsRefused")]
    [TestCase("http://127.0.0.1:5101/mcp?house=3", TestName = "AnotherPort_IsRefused")]
    [TestCase("http://127.0.0.1:5100/mcp/other?house=3", TestName = "AnotherPath_IsRefused")]
    [TestCase("http://127.0.0.1:5100/MCP?house=3", TestName = "AnotherCaseOfThePath_IsRefused")]
    [TestCase("http://127.0.0.1:5100/mcp?house=4", TestName = "AnotherQuery_IsRefused")]
    [TestCase("http://127.0.0.1:5100/mcp", TestName = "NoQuery_IsRefused")]
    [TestCase("http://me@127.0.0.1:5100/mcp?house=3", TestName = "AUser_IsRefused")]
    public void AnotherAddress_IsRefused(string other)
    {
        var sent = new StubHandler(_ => new HttpResponseMessage(HttpStatusCode.Accepted));
        using HttpMessageInvoker sender = Over(sent);
        using var request = new HttpRequestMessage(HttpMethod.Post, other);

        Assert.Multiple(() =>
        {
            Assert.That(async () => await sender.SendAsync(request, CancellationToken.None),
                Throws.InvalidOperationException.With.Message.Contains("gate").And.Message.Not.Contains("127.0.0.1")
                    .And.Message.Not.Contains("localhost"));
            Assert.That(sent.Requests, Is.Empty);
        });
    }

    /// <summary>The way round the check, a request sent without awaiting, is shut.</summary>
    [Test]
    public void ARequestThatBlocks_IsRefused()
    {
        using HttpMessageInvoker sender = Over(new BlockingStub());
        using var request = new HttpRequestMessage(HttpMethod.Post, "http://127.0.0.1:5101/mcp");

        Assert.That(() => sender.Send(request, CancellationToken.None), Throws.InstanceOf<NotSupportedException>());
    }

    /// <summary>A reply that says it is short and isn't is still stopped at the cap, and its kind is kept.</summary>
    [Test]
    public async Task ALengthTheServerSays_IsNotBelieved()
    {
        using HttpMessageInvoker sender = Over(new StubHandler(_ => SaidToBeShort(bytes: 101)));
        using var request = new HttpRequestMessage(HttpMethod.Post, Named);

        using HttpResponseMessage reply = await sender.SendAsync(request, CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(reply.Content.Headers.ContentType?.MediaType, Is.EqualTo("application/json"));
            Assert.That(reply.Content.Headers.ContentLength, Is.Null, "nothing may make room by what the server said");
            Assert.That(async () => await reply.Content.ReadAsByteArrayAsync(),
                Throws.InstanceOf<InvalidDataException>().With.Message.Contains("100 bytes"));
        });
    }

    /// <summary>
    /// A message counts as never sent when no connection was made for it and nothing of it was written, and only a
    /// message does: the rest of an answer that can't be fetched follows one that was sent.
    /// </summary>
    [TestCase("POST", HttpRequestError.NameResolutionError, false, true)]
    [TestCase("POST", HttpRequestError.ConnectionError, false, true)]
    [TestCase("POST", HttpRequestError.SecureConnectionError, false, true)]
    [TestCase("POST", HttpRequestError.ConnectionError, true, false, TestName = "AMessageThatBeganToLeave_IsNoMiss")]
    [TestCase("POST", HttpRequestError.ResponseEnded, false, false)]
    [TestCase("POST", HttpRequestError.Unknown, false, false)]
    [TestCase("GET", HttpRequestError.ConnectionError, false, false)]
    [TestCase("DELETE", HttpRequestError.ConnectionError, false, false)]
    public void OnlyAMessageThatNeverLeft_IsNotReached(string verb, HttpRequestError error, bool leaves, bool never)
    {
        var failure = new HttpRequestException(error, "127.0.0.1:5100 is gone");
        using HttpMessageInvoker sender = Over(new FailingNetwork(failure, leaves));
        using HttpRequestMessage request = Asking(verb);

        Exception? thrown = Assert.CatchAsync(() => sender.SendAsync(request, CancellationToken.None));

        AssertIsNotReached(thrown, failure, never);
    }

    /// <summary>
    /// The connect limit of .NET's sockets, which comes as a cancel with the timeout inside, is a miss too, also when
    /// the caller's own limit ran out in the same moment. A cancel without it is the caller's, and stays one.
    /// </summary>
    [TestCase("POST", true, false, true)]
    [TestCase("POST", true, true, false)]
    [TestCase("POST", false, false, false)]
    [TestCase("GET", true, false, false)]
    public void TheConnectLimit_IsNotReached(string verb, bool isTheLimits, bool leaves, bool never)
    {
        using var caller = new CancellationTokenSource();
        caller.Cancel();
        var failure = new TaskCanceledException("stopped", isTheLimits ? new TimeoutException() : null, caller.Token);
        using HttpMessageInvoker sender = Over(new FailingNetwork(failure, leaves));
        using HttpRequestMessage request = Asking(verb);

        Exception? thrown = Assert.CatchAsync(() => sender.SendAsync(request, caller.Token));

        AssertIsNotReached(thrown, failure, never);
    }

    /// <summary>A message arrives as it was given, with its headers and its length, or none when it has none.</summary>
    [TestCase(true)]
    [TestCase(false)]
    public async Task AMessage_ArrivesAsItWasGiven(bool hasALength)
    {
        var network = new ListeningNetwork();
        using HttpMessageInvoker sender = Over(network);
        using var request = new HttpRequestMessage(HttpMethod.Post, Named);
        request.Content = hasALength ? new StringContent("7 up") : JsonContent.Create("7 up");

        using HttpResponseMessage reply = await sender.SendAsync(request, CancellationToken.None);

        Assert.That(network.Came, Is.EqualTo(hasALength
            ? "text/plain; charset=utf-8, 4 long: 7 up"
            : "application/json; charset=utf-8,  long: \"7 up\""));
    }

    /// <summary>
    /// A miss names the server and no address, with .NET's failure under it; any other is .NET's own.
    /// </summary>
    private static void AssertIsNotReached(Exception? thrown, Exception failure, bool never) => Assert.Multiple(() =>
    {
        Assert.That(thrown is ServerNotReachedException, Is.EqualTo(never), $"{thrown}");
        Assert.That(never ? thrown?.InnerException : thrown, Is.SameAs(failure));
        if (never) Assert.That(thrown?.Message, Does.Contain("gate").And.Not.Contain("127.0.0.1"));
    });

    /// <summary>A request to the address: a message when it is a POST, and one with nothing in it otherwise.</summary>
    private static HttpRequestMessage Asking(string verb)
    {
        var request = new HttpRequestMessage(new HttpMethod(verb), Named);
        if (request.Method == HttpMethod.Post) request.Content = JsonContent.Create("turn");
        return request;
    }

    /// <summary>The handler over a stand-in for the network, with a cap of 100 bytes.</summary>
    private static HttpMessageInvoker Over(HttpMessageHandler network)
    {
        var limits = new McpServerLimits { ReplyBytes = 100 };
        var unpinned = new CertificatePinCheck([]);
        return new HttpMessageInvoker(new NamedAddressHandler("gate", Named, limits, new FakeTimeProvider(), unpinned,
            network));
    }

    /// <summary>A JSON reply of this many bytes that says it has one.</summary>
    private static HttpResponseMessage SaidToBeShort(int bytes)
    {
        var content = new StreamContent(new MemoryStream(new byte[bytes]));
        content.Headers.ContentType = new("application/json");
        content.Headers.ContentLength = 1;
        return new HttpResponseMessage(HttpStatusCode.OK) { Content = content };
    }

    /// <summary>A network that fails like this, before a message was written to it or after.</summary>
    private sealed class FailingNetwork(Exception failure, bool isWrittenTo) : HttpMessageHandler
    {
        /// <inheritdoc/>
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            if (isWrittenTo) await request.Content!.CopyToAsync(Stream.Null, CancellationToken.None);
            throw failure;
        }
    }

    /// <summary>A network that keeps what came: its kind, the length it says it has, and itself.</summary>
    private sealed class ListeningNetwork : HttpMessageHandler
    {
        /// <summary>What came, in one line.</summary>
        public string? Came { get; private set; }

        /// <inheritdoc/>
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            // The length first, since reading the rest would count it.
            HttpContent content = request.Content!;
            var said = $"{content.Headers.ContentType}, {content.Headers.ContentLength} long";
            Came = $"{said}: {await content.ReadAsStringAsync(cancellationToken)}";
            return new HttpResponseMessage(HttpStatusCode.Accepted);
        }
    }

    /// <summary>A network that answers a request sent without awaiting.</summary>
    private sealed class BlockingStub : HttpMessageHandler
    {
        /// <inheritdoc/>
        protected override HttpResponseMessage Send(HttpRequestMessage request, CancellationToken cancellationToken) =>
            new(HttpStatusCode.OK);

        /// <inheritdoc/>
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,
            CancellationToken cancellationToken) => Task.FromResult(Send(request, cancellationToken));
    }
}
