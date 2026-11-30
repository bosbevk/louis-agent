using System.Net;
using System.Text;
using LouisAgent.Testing;
using LouisAgent.Web.Api;
using LouisAgent.Web.Api.Approvals;
using LouisAgent.Web.Chats;
using LouisAgent.Web.Chats.Approvals;
using LouisAgent.Web.Chats.Words;
using LouisAgent.Web.Storage;
using LouisAgent.Web.Text;
using Microsoft.Extensions.Time.Testing;
using ChatModel = LouisAgent.Web.Chats.Chat;

namespace LouisAgent.Web.Tests.Chats.Approvals;

/// <summary>
/// The chat shows its cards as the API holds their requests. While a turn keeps the API busy it asks again, waiting
/// longer each time, for up to two minutes; a chat the API let go, or a network that failed, is not asked again; a
/// newer chat stops the asking for the one before; and only an answer the API gave changes a card.
/// </summary>
public class ShowAsTheApiHoldsTests
{
    /// <summary>The session every request goes to.</summary>
    private const string Session = "sess_busy";

    /// <summary>What the API holds once the turn is done: the request approved.</summary>
    private const string Approved = """{"approvals":[{"request_id":"r1","stage":"done","outcome":"approved"}]}""";

    /// <summary>The API's 409 while a turn runs.</summary>
    private const string Busy = """{"type":"error","error":{"type":"conflict","message":"A turn is running."}}""";

    /// <summary>A chat with one card waiting, the approvals it is shown by, and the API's answers in order.</summary>
    private sealed class Harness
    {
        /// <summary>The API's answers to the states route, in order; the last one repeats.</summary>
        private readonly Queue<Func<HttpResponseMessage>> _answers;

        /// <summary>The calls the API got.</summary>
        public readonly StubHandler Handler;

        /// <summary>The clock the waits are measured on.</summary>
        public readonly FakeTimeProvider Clock = new(new DateTimeOffset(2026, 11, 30, 12, 0, 0, TimeSpan.Zero));

        /// <summary>The card the chat shows.</summary>
        public readonly PendingApproval Card = new("r1", "WriteWorkspaceFile");

        /// <summary>The chat that holds the card.</summary>
        public readonly ChatModel Chat = new() { SessionId = Session };

        /// <summary>What shows the cards.</summary>
        public readonly ChatApprovals Approvals;

        /// <summary>A chat whose API answers the states route with these, in order.</summary>
        public Harness(params Func<HttpResponseMessage>[] answers)
        {
            _answers = new Queue<Func<HttpResponseMessage>>(answers);
            Handler = new StubHandler(_ => _answers.Count > 1 ? _answers.Dequeue()() : _answers.Peek()());
            var settings = new ChatSettings();
            var api = new AgentApi(new HttpClient(Handler) { BaseAddress = new Uri("http://localhost/") }, settings);
            Approvals = new ChatApprovals(new ApprovalApi(api), new ChatWords(new ChatText()), Clock);
            Chat.Turns.Add(new Turn { Approvals = [Card] });
        }

        /// <summary>How many times the chat asked the API.</summary>
        public int Asked => Handler.Requests.Count;

        /// <summary>
        /// Lets the clock run a second at a time, the asking answered as it goes, until it is done or the time is up.
        /// </summary>
        public async Task RunAsync(Task showing, TimeSpan upTo)
        {
            for (var run = TimeSpan.Zero; run <= upTo && !showing.IsCompleted; run += TimeSpan.FromSeconds(1))
            {
                await Task.Delay(5);
                Clock.Advance(TimeSpan.FromSeconds(1));
            }

            await Task.Delay(5);
        }
    }

    /// <summary>An answer of the API, with its status and its JSON.</summary>
    private static Func<HttpResponseMessage> Answer(HttpStatusCode status, string json) => () =>
        new HttpResponseMessage(status) { Content = new StringContent(json, Encoding.UTF8, "application/json") };

    /// <summary>Busy twice, then free: the chat asks again, and shows what the API holds.</summary>
    [Test]
    public async Task BusyThenFree_ShowsWhatTheApiHolds()
    {
        var h = new Harness(Answer(HttpStatusCode.Conflict, Busy), Answer(HttpStatusCode.Conflict, Busy),
            Answer(HttpStatusCode.OK, Approved));

        var showing = h.Approvals.ShowAsTheApiHoldsAsync(h.Chat);
        await h.RunAsync(showing, TimeSpan.FromSeconds(10));

        Assert.Multiple(() =>
        {
            Assert.That(showing.IsCompleted, Is.True);
            Assert.That(h.Asked, Is.EqualTo(3));
            Assert.That(h.Card.State, Is.EqualTo(ApprovalState.Approved));
        });
    }

    /// <summary>Busy for good: the chat stops asking after two minutes, and the card stays as it was.</summary>
    [Test]
    public async Task BusyForGood_StopsAfterTwoMinutes_AndKeepsTheCard()
    {
        var h = new Harness(Answer(HttpStatusCode.Conflict, Busy));

        var showing = h.Approvals.ShowAsTheApiHoldsAsync(h.Chat);
        await h.RunAsync(showing, TimeSpan.FromMinutes(3));
        int askedByTwoMinutes = h.Asked;
        h.Clock.Advance(TimeSpan.FromMinutes(5));
        await Task.Delay(20);

        Assert.Multiple(() =>
        {
            Assert.That(showing.IsCompleted, Is.True, "the chat still asks after two minutes");
            Assert.That(askedByTwoMinutes, Is.GreaterThan(5));
            Assert.That(h.Asked, Is.EqualTo(askedByTwoMinutes), "the chat asked again after it gave up");
            Assert.That(h.Card.State, Is.EqualTo(ApprovalState.Waiting));
        });
    }

    /// <summary>A chat the API let go is asked once, and its card stays as it was.</summary>
    [Test]
    public async Task AChatTheApiLetGo_IsAskedOnce()
    {
        var h = new Harness(Answer(HttpStatusCode.NotFound,
            """{"type":"error","error":{"type":"not_found","message":"No such session."}}"""));

        var showing = h.Approvals.ShowAsTheApiHoldsAsync(h.Chat);
        await h.RunAsync(showing, TimeSpan.FromSeconds(30));

        Assert.Multiple(() =>
        {
            Assert.That(h.Asked, Is.EqualTo(1));
            Assert.That(h.Card.State, Is.EqualTo(ApprovalState.Waiting));
        });
    }

    /// <summary>A network that failed is asked once, and the card stays as it was.</summary>
    [Test]
    public async Task ANetworkThatFailed_IsAskedOnce()
    {
        var h = new Harness(() => throw new HttpRequestException("No route to the API."));

        var showing = h.Approvals.ShowAsTheApiHoldsAsync(h.Chat);
        await h.RunAsync(showing, TimeSpan.FromSeconds(30));

        Assert.Multiple(() =>
        {
            Assert.That(h.Asked, Is.EqualTo(1));
            Assert.That(h.Card.State, Is.EqualTo(ApprovalState.Waiting));
        });
    }

    /// <summary>
    /// Let go while the API is busy, as when the person leaves the chat page, it stops asking at once, and asks
    /// nothing more however long the API stays busy.
    /// </summary>
    [Test]
    public async Task LetGoWhileBusy_StopsAsking()
    {
        var h = new Harness(Answer(HttpStatusCode.Conflict, Busy));
        var showing = h.Approvals.ShowAsTheApiHoldsAsync(h.Chat);
        await Task.Delay(5);

        await h.Approvals.DisposeAsync();
        await h.RunAsync(showing, TimeSpan.FromMinutes(3));

        Assert.Multiple(() =>
        {
            Assert.That(showing.IsCompleted, Is.True);
            Assert.That(h.Asked, Is.EqualTo(1), "the chat kept asking after it was let go");
            Assert.That(h.Card.State, Is.EqualTo(ApprovalState.Waiting));
        });
    }

    /// <summary>
    /// Another chat opened while the API is busy stops the asking for this one: the API's later answer never reaches
    /// this chat's card.
    /// </summary>
    [Test]
    public async Task AnotherChatOpened_StopsTheAskingForThisOne()
    {
        var h = new Harness(Answer(HttpStatusCode.Conflict, Busy), Answer(HttpStatusCode.OK, Approved));
        var showing = h.Approvals.ShowAsTheApiHoldsAsync(h.Chat);
        await Task.Delay(5);

        await h.Approvals.ShowAsTheApiHoldsAsync(null);
        await h.RunAsync(showing, TimeSpan.FromSeconds(10));

        Assert.Multiple(() =>
        {
            Assert.That(showing.IsCompleted, Is.True);
            Assert.That(h.Asked, Is.EqualTo(1));
            Assert.That(h.Card.State, Is.EqualTo(ApprovalState.Waiting));
        });
    }
}
