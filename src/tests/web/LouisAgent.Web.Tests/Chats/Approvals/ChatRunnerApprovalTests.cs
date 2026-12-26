using System.Net;
using System.Text;
using System.Text.Json;
using LouisAgent.SessionStream;
using LouisAgent.SessionStream.Wire.Requests.Approvals;
using LouisAgent.SessionStream.Wire.Requests.Skills;
using LouisAgent.Testing;
using LouisAgent.Web.Api;
using LouisAgent.Web.Chats;
using LouisAgent.Web.Chats.Approvals;
using LouisAgent.Web.Storage;
using LouisAgent.Web.Text;
using Microsoft.Extensions.Time.Testing;
using ChatModel = LouisAgent.Web.Chats.Chat;

namespace LouisAgent.Web.Tests.Chats.Approvals;

/// <summary>
/// The chat's side of a request for approval: the request shows on its turn as one waiting for an answer, a button
/// sends the answer and runs nothing, the last one plays the turn that goes on as a message's turn is played, and an
/// answer the API refuses says why and leaves the request waiting.
/// </summary>
public class ChatRunnerApprovalTests
{
    /// <summary>The session every request goes to.</summary>
    private const string Session = "sess_approvals";

    /// <summary>A runner on a chat with a turn waiting on two requests, over an API that answers as told.</summary>
    private sealed class Harness
    {
        /// <summary>How many requests still wait after each answer the API takes, in order.</summary>
        private readonly Queue<int> _outstanding;

        /// <summary>The API's answer to an answer, when it refuses one.</summary>
        private readonly HttpStatusCode? _refusal;

        /// <summary>The calls the API got.</summary>
        public readonly StubHandler Handler;

        /// <summary>The runner under test.</summary>
        public readonly ChatRunner Runner;

        /// <summary>The chat the runner holds.</summary>
        public readonly ChatModel Chat = new() { SessionId = Session };

        /// <summary>The turn that ended waiting on the two requests.</summary>
        public readonly Turn Asked = new() { UserText = "write two files" };

        /// <summary>The ends of turns told.</summary>
        public int Ended;

        /// <summary>The runner's clock, at a moment no machine's local time could be mistaken for.</summary>
        public readonly FakeTimeProvider Clock =
            new(new DateTimeOffset(2026, 11, 30, 12, 0, 0, TimeSpan.Zero));

        /// <summary>The API refuses the person's new message.</summary>
        private readonly bool _messageRefused;

        /// <summary>The API can't go on with the answers' turn.</summary>
        public bool ContinueFails { get; init; }

        /// <summary>What the API says of the chat's approvals, as its JSON; empty for a chat with none.</summary>
        public string States { get; init; } = """{"approvals":[]}""";

        /// <summary>
        /// A runner whose API takes answers leaving these many waiting, or refuses them, and takes or refuses a
        /// message.
        /// </summary>
        public Harness(int[] outstanding, HttpStatusCode? refusal = null, bool messageRefused = false)
        {
            _outstanding = new Queue<int>(outstanding);
            _refusal = refusal;
            _messageRefused = messageRefused;
            Handler = new StubHandler(AnswerOf);
            var settings = new ChatSettings();
            var api = new AgentApi(new HttpClient(Handler) { BaseAddress = new Uri("http://localhost/") }, settings);
            Runner = new ChatRunner(api, new ChatStore(new RecordingJSRuntime(), settings), new ChatText(),
                () => Task.FromResult(Session), Clock)
            { Chat = Chat };
            Runner.TurnEnded += () => Ended++;
            TurnStream.Apply(Asked, Requested("r1", "c1", "approved.md"));
            TurnStream.Apply(Asked, Requested("r2", "c2", "rejected.md"));
            Chat.Turns.Add(Asked);
        }

        /// <summary>The API's answer to one call.</summary>
        private HttpResponseMessage AnswerOf(HttpRequestMessage request)
        {
            string path = request.RequestUri!.AbsolutePath;
            if (path == $"/v1/sessions/{Session}/approvals" && request.Method == HttpMethod.Get)
                return Text(HttpStatusCode.OK, States, "application/json");
            if (path == $"/v1/sessions/{Session}/approvals/continue" && ContinueFails)
                return Text(HttpStatusCode.ServiceUnavailable,
                    """{"type":"error","error":{"type":"overloaded","message":"Try again soon."}}""",
                    "application/json");
            if (path == $"/v1/sessions/{Session}/approvals/continue") return GoOnStream();
            // The person's new message: refused, or a turn that first names the set the API wrote over.
            if (path == $"/v1/sessions/{Session}/messages" && _messageRefused)
                return Text(HttpStatusCode.ServiceUnavailable,
                    """{"type":"error","error":{"type":"overloaded","message":"Try again soon."}}""",
                    "application/json");
            if (path == $"/v1/sessions/{Session}/messages") return GoOnStream(writtenOver: ["r1", "r2"]);
            if (_refusal is { } refused)
                return Text(refused, """{"type":"error","error":{"type":"conflict","message":"Answered already."}}""",
                    "application/json");
            return Text(HttpStatusCode.OK, $$"""{"status":"recorded","outstanding":{{_outstanding.Dequeue()}}}""",
                "application/json");
        }
    }

    /// <summary>A request in the turn's stream shows on the turn, waiting, with the call it is for.</summary>
    [Test]
    public void ARequestInTheStream_ShowsOnTheTurn_Waiting()
    {
        var turn = new Turn();

        TurnStream.Apply(turn, Requested("r1", "c1", "notes.md"));

        var waiting = turn.Approvals.Single();
        Assert.Multiple(() =>
        {
            Assert.That(waiting.RequestId, Is.EqualTo("r1"));
            Assert.That(waiting.ToolName, Is.EqualTo("WriteWorkspaceFile"));
            Assert.That(waiting.Input, Does.Contain("notes.md"));
            Assert.That(waiting.State, Is.EqualTo(ApprovalState.Waiting));
        });
    }

    /// <summary>
    /// Answering one of two sends that answer, by its name, and plays nothing; the request shows its answer.
    /// </summary>
    [TestCase(ApprovalChoice.Approved, "approved", ApprovalState.Approved)]
    [TestCase(ApprovalChoice.ApprovedForThisChat, "approved_for_this_chat", ApprovalState.ApprovedForThisChat)]
    [TestCase(ApprovalChoice.Rejected, "rejected", ApprovalState.Rejected)]
    public async Task AnsweringOneOfTwo_SendsIt_AndPlaysNothing(ApprovalChoice choice, string named,
        ApprovalState shown)
    {
        var h = new Harness([1]);

        await h.Runner.AnswerApprovalAsync(new ApprovalAnswer(h.Asked.Approvals[0], choice));

        Assert.Multiple(() =>
        {
            Assert.That(h.Handler.Requests.Single().Url, Does.EndWith($"/v1/sessions/{Session}/approvals/r1/answer"));
            Assert.That(h.Handler.Requests.Single().Body, Does.Contain($"\"answer\":\"{named}\""));
            Assert.That(h.Asked.Approvals[0].State, Is.EqualTo(shown));
            Assert.That(h.Chat.Turns, Has.Count.EqualTo(1), "a turn was played before the last answer");
        });
    }

    /// <summary>The last answer plays the turn that goes on, into a turn of its own, its end told once.</summary>
    [Test]
    public async Task TheLastAnswer_PlaysTheTurnThatGoesOn()
    {
        var h = new Harness([1, 0]);

        await h.Runner.AnswerApprovalAsync(new ApprovalAnswer(h.Asked.Approvals[0], ApprovalChoice.Approved));
        await h.Runner.AnswerApprovalAsync(new ApprovalAnswer(h.Asked.Approvals[1], ApprovalChoice.Rejected));

        var goneOn = h.Chat.Turns[^1];
        Assert.Multiple(() =>
        {
            Assert.That(h.Handler.Requests[^1].Url, Does.EndWith($"/v1/sessions/{Session}/approvals/continue"));
            Assert.That(h.Chat.Turns, Has.Count.EqualTo(2));
            Assert.That(goneOn.Blocks.Single().Text, Is.EqualTo("Written."));
            Assert.That(goneOn.StopReason, Is.EqualTo("end_turn"));
            Assert.That(h.Ended, Is.EqualTo(1));
            Assert.That(h.Runner.Streaming, Is.False);
            Assert.That(h.Chat.UpdatedAt, Is.EqualTo(h.Clock.GetUtcNow()), "the chat's time isn't the runner's clock");
        });
    }

    /// <summary>
    /// The person's new message, while a request of the set still waits, writes over every request of it, the one
    /// already answered too, as the engine rejects the whole set; an old card then sends nothing.
    /// </summary>
    [Test]
    public async Task ANewMessage_WritesOverTheWholeSet_AndAnOldCardSendsNothing()
    {
        var h = new Harness([1]);
        await h.Runner.AnswerApprovalAsync(new ApprovalAnswer(h.Asked.Approvals[0], ApprovalChoice.Approved));

        h.Runner.Draft = "never mind";
        await h.Runner.SendAsync();
        int sentBefore = h.Handler.Requests.Count;
        await h.Runner.AnswerApprovalAsync(new ApprovalAnswer(h.Asked.Approvals[1], ApprovalChoice.Rejected));

        Assert.Multiple(() =>
        {
            Assert.That(h.Asked.Approvals.Select(request => request.State),
                Is.EqualTo(new[] { ApprovalState.WrittenOver, ApprovalState.WrittenOver }));
            Assert.That(h.Handler.Requests, Has.Count.EqualTo(sentBefore), "a written-over card sent an answer");
        });
    }

    /// <summary>
    /// A chat opened from the browser's store shows its cards as the API holds them, not as the browser saved them:
    /// an answer the API kept shows on its card, though the browser was reloaded before it saved.
    /// </summary>
    [Test]
    public async Task OpeningAChat_ShowsItsCardsAsTheApiHoldsThem()
    {
        var h = new Harness([])
        {
            States = """
                     {"approvals":[{"request_id":"r1","stage":"answered","outcome":"approved"},
                     {"request_id":"r2","stage":"waiting","outcome":null}]}
                     """
        };

        await h.Runner.ShowApprovalsAsTheApiHoldsThemAsync();

        Assert.That(h.Asked.Approvals.Select(request => request.State),
            Is.EqualTo(new[] { ApprovalState.Approved, ApprovalState.Waiting }));
    }

    /// <summary>
    /// When the answers' turn can't go on, the cards show what the API still holds: a set it waits on again shows
    /// its buttons again, rather than answers that never ran.
    /// </summary>
    [Test]
    public async Task AContinueThatFails_ShowsTheCardsAsTheApiHoldsThem()
    {
        var h = new Harness([1, 0])
        {
            ContinueFails = true,
            States = """
                     {"approvals":[{"request_id":"r1","stage":"waiting","outcome":null},
                     {"request_id":"r2","stage":"waiting","outcome":null}]}
                     """
        };

        await h.Runner.AnswerApprovalAsync(new ApprovalAnswer(h.Asked.Approvals[0], ApprovalChoice.Approved));
        await h.Runner.AnswerApprovalAsync(new ApprovalAnswer(h.Asked.Approvals[1], ApprovalChoice.Rejected));

        Assert.That(h.Asked.Approvals.Select(request => request.State),
            Is.EqualTo(new[] { ApprovalState.Waiting, ApprovalState.Waiting }));
    }

    /// <summary>
    /// A message the API refuses wrote nothing over, so the cards stay as they were: the API, not the browser, says
    /// what a message cancelled.
    /// </summary>
    [Test]
    public async Task AMessageTheApiRefuses_LeavesTheCardsAsTheyWere()
    {
        var h = new Harness([1], messageRefused: true);
        await h.Runner.AnswerApprovalAsync(new ApprovalAnswer(h.Asked.Approvals[0], ApprovalChoice.Approved));

        h.Runner.Draft = "never mind";
        await h.Runner.SendAsync();

        Assert.That(h.Asked.Approvals.Select(request => request.State),
            Is.EqualTo(new[] { ApprovalState.Approved, ApprovalState.Waiting }));
    }

    /// <summary>
    /// A chat saved in the browser with a card still waiting and a skill still undecided comes back as it was, so a
    /// reload shows the same buttons; a card's state, written over among them, comes back with it.
    /// </summary>
    [Test]
    public void AChatWithAWaitingCard_ComesBackAsItWasSaved()
    {
        var h = new Harness([]);
        var drafted = new Dictionary<string, string>
        {
            ["name"] = "line-count",
            ["description"] = "Counts lines."
        };
        TurnStream.Apply(h.Asked, SessionEvent.From("skill_drafted", JsonSerializer.SerializeToElement(drafted)));
        h.Asked.Approvals[1].State = ApprovalState.WrittenOver;
        var web = new JsonSerializerOptions(JsonSerializerDefaults.Web);

        var read = JsonSerializer.Deserialize<ChatModel>(JsonSerializer.Serialize(h.Chat, web), web)!.Turns.Single();

        Assert.Multiple(() =>
        {
            Assert.That(read.Approvals.Select(request => (request.RequestId, request.ToolName, request.State)),
                Is.EqualTo(h.Asked.Approvals.Select(request => (request.RequestId, request.ToolName, request.State))));
            Assert.That(read.Approvals[0].Input, Is.EqualTo(h.Asked.Approvals[0].Input));
            Assert.That(read.DraftedSkills.Select(skill => (skill.Name, skill.Description, skill.Decision)),
                Is.EqualTo(new[] { ("line-count", (string?)"Counts lines.", (SkillDecision?)null) }));
        });
    }

    /// <summary>A request shows on its turn whether the API says it is asked every time.</summary>
    [TestCase(true)]
    [TestCase(false)]
    public void ARequestInTheStream_CarriesWhetherItIsAskedEveryTime(bool eachTime)
    {
        var turn = new Turn();

        TurnStream.Apply(turn, Requested("r1", "c1", "notes.md", eachTime));

        Assert.That(turn.Approvals.Single().EachTime, Is.EqualTo(eachTime));
    }

    /// <summary>
    /// A card asked every time is saved marked, and comes back marked after a reload, also once it shows its request as
    /// the API holds it, which says nothing of the mark.
    /// </summary>
    [Test]
    public async Task ACardAskedEveryTime_StaysMarked_AfterAReload()
    {
        var h = new Harness([])
        {
            States = """{"approvals":[{"request_id":"r3","stage":"answered","outcome":"approved"}]}"""
        };
        TurnStream.Apply(h.Asked, Requested("r3", "c3", "camera.md", eachTime: true));
        var web = new JsonSerializerOptions(JsonSerializerDefaults.Web);
        h.Runner.Chat = JsonSerializer.Deserialize<ChatModel>(JsonSerializer.Serialize(h.Chat, web), web)!;

        await h.Runner.ShowApprovalsAsTheApiHoldsThemAsync();

        var cards = h.Runner.Chat.Turns.Single().Approvals;
        Assert.Multiple(() =>
        {
            Assert.That(cards.Select(card => card.EachTime), Is.EqualTo(new[] { false, false, true }));
            Assert.That(cards[^1].State, Is.EqualTo(ApprovalState.Approved));
        });
    }

    /// <summary>An answer the API refuses says why, and the request still waits for one it takes.</summary>
    [Test]
    public async Task ARefusedAnswer_SaysWhy_AndTheRequestStillWaits()
    {
        var h = new Harness([], HttpStatusCode.Conflict);

        await h.Runner.AnswerApprovalAsync(new ApprovalAnswer(h.Asked.Approvals[0], ApprovalChoice.Approved));

        Assert.Multiple(() =>
        {
            Assert.That(h.Runner.Notice, Is.Not.Null.And.Not.Empty);
            Assert.That(h.Asked.Approvals[0].State, Is.EqualTo(ApprovalState.Waiting));
            Assert.That(h.Chat.Turns, Has.Count.EqualTo(1));
        });
    }

    /// <summary>A request for approval to write this file, as the API streams it.</summary>
    private static SessionEvent Requested(string requestId, string callId, string file, bool eachTime = false)
    {
        var input = new Dictionary<string, string> { ["relativePath"] = file, ["content"] = "written" };
        var data = new Dictionary<string, object>
        {
            ["type"] = "approval_request",
            ["request_id"] = requestId,
            ["tool_use_id"] = callId,
            ["name"] = "WriteWorkspaceFile",
            ["input"] = input,
            ["each_time"] = eachTime
        };
        return SessionEvent.From("approval_request", JsonSerializer.SerializeToElement(data));
    }

    /// <summary>The turn that goes on, as the API streams it: one line of text, ended as a turn ends.</summary>
    private static HttpResponseMessage GoOnStream(string[]? writtenOver = null)
    {
        // The requests the API wrote over, named first, when it wrote any over.
        string named = string.Join(",", (writtenOver ?? []).Select(id => $"\"{id}\""));
        (string Type, string Data)[] over = writtenOver is null
            ? []
            : [("approvals_written_over", $$"""{"type":"approvals_written_over","request_ids":[{{named}}]}""")];
        (string Type, string Data)[] events =
        [
            ("message_start", """{"type":"message_start","message":{"toolsets":[]}}"""),
            .. over,
            ("content_block_start", """{"index":0,"content_block":{"type":"text","text":""}}"""),
            ("content_block_delta", """{"index":0,"delta":{"type":"text_delta","text":"Written."}}"""),
            ("content_block_stop", """{"index":0}"""),
            ("message_delta", """{"delta":{"stop_reason":"end_turn"}}"""),
            ("message_stop", """{"type":"message_stop"}""")
        ];
        string stream = string.Concat(events.Select(e => $"event: {e.Type}\ndata: {e.Data}\n\n"));
        return Text(HttpStatusCode.OK, stream, "text/event-stream");
    }

    /// <summary>An answer with this status and body.</summary>
    private static HttpResponseMessage Text(HttpStatusCode status, string body, string mediaType) =>
        new(status) { Content = new StringContent(body, Encoding.UTF8, mediaType) };
}
