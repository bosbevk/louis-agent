using System.Net;
using LouisAgent.Core.Mcp.Connecting;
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

    /// <summary>The handler over a stand-in for the network, with a cap of 100 bytes.</summary>
    private static HttpMessageInvoker Over(HttpMessageHandler network)
    {
        var limits = new McpServerLimits { ReplyBytes = 100 };
        return new HttpMessageInvoker(new NamedAddressHandler("gate", Named, limits, new FakeTimeProvider(), network));
    }

    /// <summary>A JSON reply of this many bytes that says it has one.</summary>
    private static HttpResponseMessage SaidToBeShort(int bytes)
    {
        var content = new StreamContent(new MemoryStream(new byte[bytes]));
        content.Headers.ContentType = new("application/json");
        content.Headers.ContentLength = 1;
        return new HttpResponseMessage(HttpStatusCode.OK) { Content = content };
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
