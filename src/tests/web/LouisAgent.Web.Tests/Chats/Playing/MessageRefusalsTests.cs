using System.Net;
using LouisAgent.Api.Contracts;
using LouisAgent.Web.Api;
using LouisAgent.Web.Chats.Playing;
using LouisAgent.Web.Storage;

namespace LouisAgent.Web.Tests.Chats.Playing;

/// <summary>
/// Why a message was refused, read from what the API sent: only the API's own 429 says the chat is full, any 413 says
/// the message is too long, and any other failure is no refusal.
/// </summary>
public class MessageRefusalsTests
{
    /// <summary>What the client throws for a message answered this way.</summary>
    private static async Task<AgentApiException> SendAsync(HttpResponseMessage answer)
    {
        var client = new HttpClient(new StubHandler(_ => answer)) { BaseAddress = new Uri("http://localhost/") };
        var api = new AgentApi(client, new ChatSettings());
        try
        {
            await foreach (var _ in api.StreamMessageAsync("sess_play", "Hello", []))
            {
            }
        }
        catch (AgentApiException refused)
        {
            return refused;
        }

        throw new AssertionException("the message was not refused");
    }

    /// <summary>The API's 429 on a message means the chat has had its messages.</summary>
    [Test]
    public async Task TheApis429_IsAFullChat()
    {
        var refused = await SendAsync(VisitorRefusals.ChatIsFull());

        Assert.Multiple(() =>
        {
            Assert.That(refused.Kind, Is.EqualTo(ApiErrorKind.RateLimit));
            Assert.That(MessageRefusals.Of(refused), Is.EqualTo(MessageRefusal.ChatIsFull));
        });
    }

    /// <summary>A 429 from something in front of the API says nothing of the chat.</summary>
    [Test]
    public async Task AProxys429_IsNoRefusal()
    {
        var refused = await SendAsync(VisitorRefusals.FromAProxy());

        Assert.Multiple(() =>
        {
            Assert.That(refused.Kind, Is.Null);
            Assert.That(MessageRefusals.Of(refused), Is.Null);
        });
    }

    /// <summary>A gateway may send errors in the API's shape; without the API's type its 429 is no refusal.</summary>
    [TestCase(true)]
    [TestCase(false)]
    public async Task AGateways429_InTheApisShape_IsNoRefusal(bool withItsOwnType)
    {
        var refused = await SendAsync(VisitorRefusals.FromAGateway(withItsOwnType));

        Assert.Multiple(() =>
        {
            Assert.That(MessageRefusals.Of(refused), Is.Null);
            Assert.That(refused.Message, Is.EqualTo("Slow down."));
        });
    }

    /// <summary>A 413 means the message is too long, whoever says so: the API, or a server in front of it.</summary>
    [TestCase(true)]
    [TestCase(false)]
    public async Task Any413_IsTooLong(bool fromTheApi)
    {
        var answer = fromTheApi
            ? VisitorRefusals.TooLong()
            : new HttpResponseMessage(HttpStatusCode.RequestEntityTooLarge);

        var refused = await SendAsync(answer);

        Assert.That(MessageRefusals.Of(refused), Is.EqualTo(MessageRefusal.TooLong));
    }

    /// <summary>A server that failed, or a network that did, refused nothing.</summary>
    [Test]
    public async Task AnyOtherFailure_IsNoRefusal()
    {
        var failed = await SendAsync(new HttpResponseMessage(HttpStatusCode.InternalServerError));

        Assert.Multiple(() =>
        {
            Assert.That(MessageRefusals.Of(failed), Is.Null);
            Assert.That(MessageRefusals.Of(new HttpRequestException("down")), Is.Null);
        });
    }
}
