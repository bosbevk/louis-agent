using System.Net;
using LouisAgent.Core.Config.Limits;
using System.Text;
using System.Text.Json;
using LouisAgent.Abstractions.Packs;
using LouisAgent.Abstractions.Sessions;
using LouisAgent.Core.Delegation.Agents;
using LouisAgent.Core.Sessions.SubSessions;
using LouisAgent.Core.Usage.Records;
using static LouisAgent.Core.Tests.Delegation.FakePeer;

namespace LouisAgent.Core.Tests.Delegation.Agents;

/// <summary>
/// Asking the same agent again in a chat carries on the conversation it already has: the chat keeps one child per
/// address. A busy one and one that can't be opened right now stay open and the model is told, and one the peer
/// dropped is started again in the same call.
/// </summary>
public class AskAgentFollowUpTests
{
    /// <summary>The asker, who may ask testprod in its voice and its subagent.</summary>
    private static readonly FakeIdentity Guide =
        new("guide", voice: "testprod/voice-en", calls: ["testprod", "testprod.researcher"]);

    /// <summary>The identities this instance runs.</summary>
    private static readonly IReadOnlyList<IAgentIdentity> Identities =
        [Guide, new FakeIdentity("testprod", voice: "testprod/voice-en")];

    /// <summary>What the peer says while the session is still answering, as the API does.</summary>
    private const string Busy =
        """{"type":"error","error":{"type":"conflict_error","message":"Session sess_child is still answering."}}""";

    /// <summary>Why the peer can't open the session right now.</summary>
    private const string Reason = "Toolset 'web' needs its setting on this instance.";

    /// <summary>What the peer says while it can't open the session, as the API does.</summary>
    private const string NotNow = $$$"""{"type":"error","error":{"type":"api_error","message":"{{{Reason}}}"}}""";

    /// <summary>A reply that books with SendLead, as the peer streams it.</summary>
    private const string BookingStream = """
                                         event: content_block_start
                                         data: {"type":"content_block_start","index":0,"content_block":{"type":"tool_use","id":"toolu_a","name":"SendLead","input":{}}}

                                         event: content_block_start
                                         data: {"type":"content_block_start","index":1,"content_block":{"type":"tool_result","tool_use_id":"toolu_a","content":"Sent.","is_error":false}}

                                         event: content_block_delta
                                         data: {"type":"content_block_delta","index":2,"delta":{"type":"text_delta","text":"Booked for Friday."}}

                                         event: message_stop
                                         data: {"type":"message_stop"}

                                         """;

    /// <summary>The tools on the stub peer and the host's pairs.</summary>
    private static AskAgentTools Tools(StubHandler handler) =>
        new(Peers, Identities, "the-key", new DelegationLimits(), http: new HttpClient(handler),
            pairs: TestPairs.Host);

    /// <summary>
    /// Asks each address in turn as the guide, in one chat and one turn, on the host's default pair, and gives back
    /// the answers.
    /// </summary>
    private static async Task<List<string>> AskInOneChat(AskAgentTools tools, SubSessionRegistry chat,
        params (string Address, string Message)[] asks)
    {
        var answers = new List<string>();
        using var _ = SubSessionRegistry.Use(chat);
        using var turn = UsageScope.Begin(session: "sess_guide", turn: 1);
        using var who = TurnIdentity.Use(TurnIdentity.Of(Guide));
        foreach (var (address, message) in asks)
            answers.Add(await tools.AskAgent(address, message, TestPairs.Model, TestPairs.Effort));
        return answers;
    }

    /// <summary>
    /// A peer that meets each message with the next status given: OK is the answer, anything else that status with
    /// <paramref name="body"/>.
    /// </summary>
    private static StubHandler Meets(string body, params HttpStatusCode[] statuses)
    {
        int sent = 0;
        return Peer(() => statuses[sent++] == HttpStatusCode.OK
            ? new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(AnswerStream, Encoding.UTF8, "text/event-stream")
            }
            : Json(statuses[sent - 1], body));
    }

    /// <summary>
    /// A second ask to the same address goes to the child the chat kept, as a message in its conversation; the chat
    /// still keeps the one child.
    /// </summary>
    [Test]
    public async Task ASecondAsk_GoesOnTheKeptConversation()
    {
        var handler = Peer();
        var chat = new SubSessionRegistry(new DelegationLimits());

        var answers = await AskInOneChat(Tools(handler), chat, ("testprod", "Is a dog allowed?"),
            ("TestProd", "Book the garden room for Friday."));

        using var followUp = JsonDocument.Parse(handler.Requests[3].Body!);
        Assert.Multiple(() =>
        {
            Assert.That(Calls(handler),
                Is.EqualTo(new[]
                {
                    "POST /v1/sessions", "POST /v1/sessions/sess_child/messages",
                    "GET /v1/sessions/sess_child/work", "POST /v1/sessions/sess_child/messages",
                    "GET /v1/sessions/sess_child/work"
                }), "after each ask its work is read, so what the engine wrote there is seen with it");
            Assert.That(followUp.RootElement.GetProperty("message").GetString(),
                Is.EqualTo("Book the garden room for Friday."));
            Assert.That(chat.Open.Single().Address?.ToString(), Is.EqualTo("testprod"));
            Assert.That(answers[1], Does.EndWith("[Answered by testprod, did: no tools]"));
        });
    }

    /// <summary>
    /// Each answer says what that reply did, and the kept conversation holds every reply's events, in order.
    /// </summary>
    [Test]
    public async Task ItsWork_IsKeptAcrossAFollowUp_AndEachAnswerSaysWhatItDid()
    {
        var handler = Peer(Replies(AnswerStream, BookingStream));
        var chat = new SubSessionRegistry(new DelegationLimits());

        var answers = await AskInOneChat(Tools(handler), chat, ("testprod", "Is a dog allowed?"),
            ("testprod", "Book the garden room for Friday."));

        var work = chat.Open.Single().Work;
        Assert.Multiple(() =>
        {
            Assert.That(answers[0], Does.EndWith("[Answered by testprod, did: no tools]"));
            Assert.That(answers[1], Does.Contain("\">\nBooked for Friday.").And.EndWith("did: SendLead: Sent.]"));
            Assert.That(work.Calls().Select(call => call.Name), Is.EqualTo(new[] { "SendLead" }));
            Assert.That(work.Events.Count(e => e.Type == "message_stop"), Is.EqualTo(2), "both replies");
            Assert.That(chat.Open.Single().SeenAsks, Is.EqualTo(2), "this chat saw both of its own asks");
        });
    }

    /// <summary>
    /// What the engine itself wrote to the agent during this chat's own ask, a reply cut off and carried on, is seen
    /// with the ask, so the next turn isn't told someone else wrote there.
    /// </summary>
    [Test]
    public async Task TheEnginesOwnNoticesDuringAnAsk_AreSeenWithIt()
    {
        const string work = """
                            {"session_id":"sess_child","steps":[{"kind":"asked","text":"Is a dog allowed?"},
                            {"kind":"asked","text":"Carry on from where you stopped."},{"kind":"said","text":"Yes."}]}
                            """;
        var handler = new StubHandler(request => request.Method == HttpMethod.Get
            ? Json(HttpStatusCode.OK, work)
            : Answer(request));
        var chat = new SubSessionRegistry(new DelegationLimits());

        await AskInOneChat(Tools(handler), chat, ("testprod", "Is a dog allowed?"));

        Assert.That(chat.Open.Single().SeenAsks, Is.EqualTo(2));
    }

    /// <summary>Each address has a conversation of its own, and a later ask picks the one with its address.</summary>
    [Test]
    public async Task EachAddress_HasItsOwnConversation()
    {
        var handler = PeerWithIds();
        var chat = new SubSessionRegistry(new DelegationLimits());

        await AskInOneChat(Tools(handler), chat, ("testprod", "a"), ("testprod.researcher", "b"), ("testprod", "c"));

        Assert.That(Calls(handler).Where(call => call.EndsWith("/messages")),
            Is.EqualTo(new[]
            {
                "POST /v1/sessions/sess_1/messages", "POST /v1/sessions/sess_2/messages",
                "POST /v1/sessions/sess_1/messages"
            }));
    }

    /// <summary>
    /// A child still answering (409) is not closed: it stays kept, and the model is told to wait and ask again.
    /// </summary>
    [Test]
    public async Task ABusyAgent_StaysOpen_AndTheModelIsToldToWait()
    {
        var handler = Meets(Busy, HttpStatusCode.OK, HttpStatusCode.Conflict);
        var chat = new SubSessionRegistry(new DelegationLimits());

        var answers = await AskInOneChat(Tools(handler), chat, ("testprod", "a"), ("testprod", "b"));

        Assert.Multiple(() =>
        {
            Assert.That(answers[1],
                Does.StartWith("Error: testprod is still answering").And.Contain("Wait for that answer"));
            Assert.That(Calls(handler), Has.None.StartsWith("DELETE"));
            Assert.That(chat.Open, Has.Count.EqualTo(1));
        });
    }

    /// <summary>
    /// A child its server has but can't open right now (503) is not closed: the server keeps it, so the chat does too,
    /// and the model reads why.
    /// </summary>
    [Test]
    public async Task AnAgentThatCantBeOpenedNow_StaysOpen_AndTheModelReadsWhy()
    {
        var handler = Meets(NotNow, HttpStatusCode.OK, HttpStatusCode.ServiceUnavailable);
        var chat = new SubSessionRegistry(new DelegationLimits());

        var answers = await AskInOneChat(Tools(handler), chat, ("testprod", "a"), ("testprod", "b"));

        Assert.Multiple(() =>
        {
            Assert.That(answers[1], Does.StartWith("Error: testprod").And.Contain("503").And.Contain(Reason));
            Assert.That(Calls(handler), Has.None.StartsWith("DELETE"));
            Assert.That(chat.Open, Has.Count.EqualTo(1));
        });
    }

    /// <summary>A child whose server fails (500) is closed and deleted there, and the model reads the failure.</summary>
    [Test]
    public async Task AnAgentWhoseServerFails_IsClosed()
    {
        var handler = Meets(NotNow, HttpStatusCode.OK, HttpStatusCode.InternalServerError);
        var chat = new SubSessionRegistry(new DelegationLimits());

        var answers = await AskInOneChat(Tools(handler), chat, ("testprod", "a"), ("testprod", "b"));

        Assert.Multiple(() =>
        {
            Assert.That(answers[1], Does.StartWith("Error: testprod").And.Contain("500"));
            Assert.That(Calls(handler), Has.One.EqualTo("DELETE /v1/sessions/sess_child"));
            Assert.That(chat.Open, Is.Empty);
        });
    }

    /// <summary>
    /// A child the peer dropped (404) is forgotten, and the same ask opens a new conversation in the same call, whose
    /// answer says it is new.
    /// </summary>
    [Test]
    public async Task ADroppedConversation_IsStartedAgain_InTheSameCall()
    {
        var handler = Meets("{}", HttpStatusCode.OK, HttpStatusCode.NotFound, HttpStatusCode.OK);
        var chat = new SubSessionRegistry(new DelegationLimits());

        var answers = await AskInOneChat(Tools(handler), chat, ("testprod", "a"), ("testprod", "b"));

        Assert.Multiple(() =>
        {
            Assert.That(Calls(handler).Count(call => call == "POST /v1/sessions"), Is.EqualTo(2));
            Assert.That(answers[1], Does.Contain("new conversation").And.Not.Contain("StartSubSession"));
            Assert.That(chat.Open, Has.Count.EqualTo(1));
        });
    }
}
