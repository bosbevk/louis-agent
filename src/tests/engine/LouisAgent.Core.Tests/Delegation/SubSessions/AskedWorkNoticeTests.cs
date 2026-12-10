using System.Collections.Concurrent;
using System.Net;
using System.Text;
using LouisAgent.Core.Agent;
using LouisAgent.Core.Config;
using LouisAgent.Core.Config.Choices;
using LouisAgent.Core.Config.Limits;
using LouisAgent.Core.Hosting.Prompts;
using LouisAgent.Core.Delegation.Addresses;
using LouisAgent.Core.Delegation.SubSessions;
using LouisAgent.Core.Sessions;
using LouisAgent.Core.Sessions.Replay;
using LouisAgent.Core.Sessions.Replay.Store;
using LouisAgent.Core.Sessions.SubSessions;
using Microsoft.Extensions.AI;

namespace LouisAgent.Core.Tests.Delegation.SubSessions;

/// <summary>
/// When someone else talked to an agent this chat asked, the visitor in its own window, the chat's next turn is told
/// once, as a fact, and the agent's words are left to <c>ReadAgentWork</c>; when nothing moved it is told nothing.
/// </summary>
public class AskedWorkNoticeTests
{
    /// <summary>The server's work for the session with this many asks, each answered.</summary>
    private static string Work(int asks) =>
        $$"""{"session_id":"sess_1","steps":[{{string.Join(',', Enumerable.Range(1, asks).Select(n =>
            $$"""{"kind":"asked","text":"Question {{n}}"},{"kind":"said","text":"Answer {{n}}"}"""))}}]}""";

    /// <summary>The server's answer: this status, with this body as JSON.</summary>
    private static HttpResponseMessage Reply(HttpStatusCode status, string body = "") =>
        new(status) { Content = new StringContent(body, Encoding.UTF8, "application/json") };

    /// <summary>A server that answers the work with this status and body.</summary>
    private static StubHandler Server(HttpStatusCode status, string body = "") => new(_ => Reply(status, body));

    /// <summary>A server that takes its time, answering each read when the given work is done.</summary>
    private sealed class GatedHandler(Func<Task<HttpResponseMessage>> respond) : HttpMessageHandler
    {
        /// <summary>Answers once the work is done.</summary>
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,
            CancellationToken cancellationToken) => respond().WaitAsync(cancellationToken);
    }

    /// <summary>A chat that asked the guesthouse once, as AskAgent keeps it.</summary>
    private static async Task<SubSessionRegistry> AskedOnce(string kind = OpenSubSession.AgentKind)
    {
        var chat = new SubSessionRegistry(new DelegationLimits());
        await chat.AddAsync(new OpenSubSession(new Uri("http://self.test/"), "sess_1", "self", [], null,
            () => Task.CompletedTask)
        {
            Kind = kind,
            Address = kind == OpenSubSession.AgentKind ? new AgentAddress("seemeeu-guesthouse", null) : null,
            SeenAsks = 1
        });
        return chat;
    }

    /// <summary>The text the person's next message sends, once the notice has looked, in this chat.</summary>
    private static async Task<string> NextMessage(SubSessionRegistry chat, StubHandler server)
    {
        var conversation = new Conversation([new ChatMessage(ChatRole.System, "You are the guide.")]);
        var notice = new AskedWorkNotice(new AgentOptions(), new DelegationLimits(), new HttpClient(server), null);

        using var _ = SubSessionRegistry.Use(chat);
        foreach (string note in await notice.NotesAsync(1)) conversation.Note(note);
        return conversation.MessagesFor("What did it say?").Last().Text;
    }

    /// <summary>The visitor wrote in the window since: the next message says so, naming the agent, once.</summary>
    [Test]
    public async Task WhenTheVisitorWroteInItsWindow_TheNextTurnIsToldOnce()
    {
        var chat = await AskedOnce();
        var server = Server(HttpStatusCode.OK, Work(2));

        string first = await NextMessage(chat, server);
        string second = await NextMessage(chat, server);

        Assert.Multiple(() =>
        {
            Assert.That(first, Does.StartWith("<system-reminder>").And.Contain("seemeeu-guesthouse")
                .And.Contain("ReadAgentWork").And.EndWith("What did it say?"));
            Assert.That(first, Does.Not.Contain("Answer 2"), "the agent's words come only through ReadAgentWork");
            Assert.That(first, Does.Contain("the person you are talking with").And.Not.Contain("someone else"),
                "the one who writes in an asked agent's window is the person, so the model tells them it was them");
            Assert.That(second, Is.EqualTo("What did it say?"), "told once");
            Assert.That(chat.Open.Single().SeenAsks, Is.EqualTo(2));
        });
    }

    /// <summary>Nothing moved since this chat's own ask: the message goes as the person wrote it.</summary>
    [Test]
    public async Task WhenNothingMoved_NothingIsTold() =>
        Assert.That(await NextMessage(await AskedOnce(), Server(HttpStatusCode.OK, Work(1))),
            Is.EqualTo("What did it say?"));

    /// <summary>A server that can't say, still answering or gone, tells the model nothing it doesn't know.</summary>
    [TestCase(HttpStatusCode.Conflict)]
    [TestCase(HttpStatusCode.NotFound)]
    public async Task WhenTheServerCantSay_NothingIsTold(HttpStatusCode status) =>
        Assert.That(await NextMessage(await AskedOnce(), Server(status)), Is.EqualTo("What did it say?"));

    /// <summary>A lookup agent has no window anyone else writes in, so its server is never asked.</summary>
    [Test]
    public async Task ALookupAgent_IsNeverRead()
    {
        var server = Server(HttpStatusCode.OK, Work(3));

        string message = await NextMessage(await AskedOnce(OpenSubSession.LookupKind), server);

        Assert.Multiple(() =>
        {
            Assert.That(message, Is.EqualTo("What did it say?"));
            Assert.That(server.Requests, Is.Empty);
        });
    }

    /// <summary>
    /// The engine looks before each of the person's turns, in whichever chat the host made current, so the model reads
    /// the note at the head of their message.
    /// </summary>
    [Test]
    public async Task TheEngine_TellsTheTurn_BeforeThePersonsWords()
    {
        var model = new FakeChatClient(_ => new ChatResponse(new ChatMessage(ChatRole.Assistant, "It said yes.")));
        var options = new AgentOptions { WorkspaceRoot = TestPaths.RepoRoot };
        var engine = new AgentEngine(SkillLoader.Load(options), model, options,
            new AgentEngineParts(new EngineLimits()) { PeerHttp = new HttpClient(Server(HttpStatusCode.OK, Work(2))) });
        var chat = await AskedOnce();

        using var _ = SubSessionRegistry.Use(chat);
        await foreach (var unused in engine.StreamPromptAsync(engine.StartConversation(), "What did it say?"))
        {
        }

        Assert.That(model.Requests[0].Messages.Last(m => m.Role == ChatRole.User).Text,
            Does.StartWith("<system-reminder>").And.Contain("seemeeu-guesthouse").And.EndWith("What did it say?"));
    }

    /// <summary>
    /// A recorded turn's notes come back on its free replay with no server asked, since a replay never reads the
    /// world again; a turn that had none, and one the recording never saw, get none.
    /// </summary>
    [Test]
    public async Task ARecordedTurnsNotes_ComeBackOnItsReplay_WithNoServerAsked()
    {
        string folder = Directory.CreateTempSubdirectory("asked-work-replay").FullName;
        try
        {
            var store = new ReplayStore(folder);
            var live = Server(HttpStatusCode.OK, Work(2));
            var silent = Server(HttpStatusCode.OK, Work(3));
            var recording = new SessionReplay(WebReplayMode.Record, "run/window.1", Model: false);
            var replaying = new SessionReplay(WebReplayMode.Replay, "run/window.1", Model: true);

            // The live run: turn 1 had nothing to tell, turn 2 told that the window moved.
            IReadOnlyList<string> recorded;
            using (SessionReplay.Use(recording))
            using (SubSessionRegistry.Use(await AskedOnce()))
            {
                var notice = new AskedWorkNotice(new AgentOptions(), new DelegationLimits(), new HttpClient(live),
                    store);
                recorded = await notice.NotesAsync(2);
            }

            // The replay keeps no asked session, as AskAgent is played back, and asks no server.
            var replay = new AskedWorkNotice(new AgentOptions(), new DelegationLimits(), new HttpClient(silent), store);
            using var _ = SessionReplay.Use(replaying);
            var played = await replay.NotesAsync(2);
            var unrecorded = await replay.NotesAsync(3);

            Assert.Multiple(() =>
            {
                Assert.That(recorded, Has.Count.EqualTo(1));
                Assert.That(played, Is.EqualTo(recorded));
                Assert.That(unrecorded, Is.Empty);
                Assert.That(silent.Requests, Is.Empty);
            });
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    /// <summary>A chat that asked two agents, each once, on the servers given.</summary>
    private static async Task<SubSessionRegistry> AskedTwo(Uri first, Uri second)
    {
        var chat = new SubSessionRegistry(new DelegationLimits());
        foreach (var (peer, name) in new[] { (first, "seemeeu-guesthouse"), (second, "kloof-bakery") })
        {
            await chat.AddAsync(new OpenSubSession(peer, $"sess_{name}", "self", [], null, () => Task.CompletedTask)
            {
                Kind = OpenSubSession.AgentKind,
                Address = new AgentAddress(name, null),
                SeenAsks = 1
            });
        }

        return chat;
    }

    /// <summary>
    /// The asked agents are read together, so one slow server doesn't hold back the others: this server answers only
    /// once both reads have reached it, which reads one after another never would within the wait.
    /// </summary>
    [Test]
    public async Task TheAskedAgents_AreReadTogether()
    {
        var bothArrived = new TaskCompletionSource();
        int arrived = 0;
        var server = new GatedHandler(async () =>
        {
            if (Interlocked.Increment(ref arrived) == 2) bothArrived.SetResult();
            await bothArrived.Task;
            return Reply(HttpStatusCode.OK, Work(2));
        });
        var limits = new DelegationLimits { PeerWorkTimeout = TimeSpan.FromSeconds(2) };
        var chat = await AskedTwo(new Uri("http://self.test/"), new Uri("http://self.test/"));

        using var _ = SubSessionRegistry.Use(chat);
        var notice = new AskedWorkNotice(new AgentOptions(), limits, new HttpClient(server), null);
        var notes = await notice.NotesAsync(1);

        Assert.That(notes,
            Has.Count.EqualTo(2).And.Some.Contain("seemeeu-guesthouse").And.Some.Contain("kloof-bakery"));
    }

    /// <summary>
    /// Only the session a person talks to keeps its notes in the recording: a child's turns share its parent's
    /// trial and turn numbers, and a child is never run on a replay, since its parent's ask is played back whole.
    /// </summary>
    [Test]
    public async Task AChildsNotes_AreToldButNotRecorded()
    {
        string folder = Directory.CreateTempSubdirectory("asked-work-child").FullName;
        try
        {
            var store = new ReplayStore(folder);
            var notice = new AskedWorkNotice(new AgentOptions(), new DelegationLimits(),
                new HttpClient(Server(HttpStatusCode.OK, Work(2))), store);

            using var recording = SessionReplay.Use(new SessionReplay(WebReplayMode.Record, "run/child.1", false));
            using var chat = SubSessionRegistry.Use(await AskedOnce());
            using var child = TurnDepth.Use(1);
            var notes = await notice.NotesAsync(2);

            Assert.Multiple(async () =>
            {
                Assert.That(notes, Has.Count.EqualTo(1));
                Assert.That(await store.AsksAsync("run/child.1", ReplayKind.AskedWork), Is.Empty);
            });
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    /// <summary>
    /// A read carries the key of the peer it goes to, its own where it has one and the instance's otherwise, as every
    /// request to a peer does.
    /// </summary>
    [Test]
    public async Task EachRead_CarriesItsPeersOwnKey()
    {
        var partner = new Uri("http://partner.test/");
        var keys = new ConcurrentBag<string>();
        var server = new StubHandler(request =>
        {
            keys.Add($"{request.RequestUri!.Host} {request.Headers.GetValues("x-api-key").Single()}");
            return Reply(HttpStatusCode.OK, Work(1));
        });
        var options = new AgentOptions
        {
            AgentPeers = new Dictionary<string, Uri> { ["partner"] = partner },
            PeerKeys = new Dictionary<string, string> { ["partner"] = "partner-key" },
            DefaultPeerApiKey = "own-key"
        };

        using var _ = SubSessionRegistry.Use(await AskedTwo(partner, new Uri("http://self.test/")));
        var notice = new AskedWorkNotice(options, new DelegationLimits(), new HttpClient(server), null);
        await notice.NotesAsync(1);

        Assert.That(keys, Is.EquivalentTo(new[] { "partner.test partner-key", "self.test own-key" }));
    }

    /// <summary>The asks in a session's work are counted the same wherever they are asked about.</summary>
    [Test]
    public void TheAsks_AreTheAskedSteps() =>
        Assert.That(AgentWork.AsksIn(
        [
            new AgentWork.Step(AgentWork.StepKind.Asked, "A"),
            new AgentWork.Step(AgentWork.StepKind.Said, "B"),
            new AgentWork.Step(AgentWork.StepKind.Asked, "C")
        ]), Is.EqualTo(2));
}
