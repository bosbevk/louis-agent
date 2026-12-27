using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using LouisAgent.Abstractions.Sessions;
using LouisAgent.Api.Contracts;
using LouisAgent.Api.Sessions;
using LouisAgent.Api.Sessions.Store;
using LouisAgent.Api.Sessions.Store.Records;
using LouisAgent.Api.Testing;
using LouisAgent.Api.Tests.Endpoints.Sessions.Turns;
using LouisAgent.Choices;
using LouisAgent.Core.Agent.Approvals;
using LouisAgent.Core.Agent.Tools;
using LouisAgent.Core.Audit.Records.Decisions;
using LouisAgent.SessionStream;
using LouisAgent.SessionStream.Wire.Replies;
using LouisAgent.SessionStream.Wire.Replies.Approvals;
using LouisAgent.SessionStream.Wire.Requests;
using LouisAgent.SessionStream.Wire.Requests.Approvals;
using LouisAgent.Testing;
using LouisAgent.Testing.Audit;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;

namespace LouisAgent.Api.Tests.Endpoints.Sessions;

/// <summary>
/// The two routes for a person's answers, as the engine keeps them apart: one records an answer to one request and
/// runs nothing, saying how many still wait; the other goes on once none waits, streaming the turn as a message's is,
/// and refuses while one does. A retried answer changes nothing, and two at once go on once.
/// </summary>
public class ApprovalHandlersTests
{
    /// <summary>
    /// A chat whose model writes two files in one answer, each asked about first, then says it is done.
    /// </summary>
    private sealed class Chat(WebApplication app, HttpClient client, string id, string workspace) : IAsyncDisposable
    {
        /// <summary>The API's client.</summary>
        public HttpClient Client { get; } = client;

        /// <summary>The session's id.</summary>
        public string Id { get; } = id;

        /// <summary>The session's address.</summary>
        public string Session { get; } = $"/v1/sessions/{id}";

        /// <summary>The session as the API holds it.</summary>
        public AgentSession Held => app.Services.GetRequiredService<AgentSessions>().Get(id)!;

        /// <summary>The chat as the host's store keeps it.</summary>
        public Task<SavedSession?> SavedAsync() => app.Services.GetRequiredService<ISessionStore>().LoadAsync(id);

        /// <summary>The file a call wrote, when it ran.</summary>
        public bool Wrote(string file) => File.Exists(Path.Combine(workspace, file));

        /// <summary>The person answers the request for this call.</summary>
        public Task<HttpResponseMessage> AnswerAsync(string requestId, bool? approved)
        {
            var answer = new ApprovalAnswerRequest(approved switch
            {
                true => ApprovalChoice.Approved.Wire(),
                false => ApprovalChoice.Rejected.Wire(),
                null => null
            });
            return Client.PostAsJsonAsync($"{Session}/approvals/{requestId}/answer", answer);
        }

        /// <summary>The person says yes to this call for the rest of the chat.</summary>
        public Task<HttpResponseMessage> AnswerForThisChatAsync(string requestId)
        {
            var answer = new ApprovalAnswerRequest(ApprovalChoice.ApprovedForThisChat.Wire());
            return Client.PostAsJsonAsync($"{Session}/approvals/{requestId}/answer", answer);
        }

        /// <summary>The person asks the turn to go on.</summary>
        public Task<HttpResponseMessage> ContinueAsync() => Client.PostAsync($"{Session}/approvals/continue", null);

        /// <summary>Stops the API and removes the workspace.</summary>
        public async ValueTask DisposeAsync()
        {
            await app.DisposeAsync();
            Directory.Delete(workspace, recursive: true);
        }
    }

    /// <summary>A host's own policy that asks about every tool that destroys, every time.</summary>
    private sealed class AsksEachTime : IApprovalPolicy
    {
        /// <summary>Ask every time of what destroys, and run the rest.</summary>
        public ToolApproval Decide(ToolEffect effect, string tool, TurnIdentity? identity) =>
            effect.Destructive ? ToolApproval.AskEachTime : ToolApproval.Run;
    }

    /// <summary>
    /// A chat asked to write two files: the turn ends with a request for each, which are returned in order. The turn
    /// of this number breaks before it streams, when one is named, and with a task the server isn't finished with it
    /// before that is done.
    /// </summary>
    private static async Task<(Chat Chat, List<ApprovalRequested> Asked)> AskedAsync(IApprovalPolicy? policy = null,
        int? broken = null, Task? finished = null)
    {
        string workspace = Directory.CreateTempSubdirectory("approvals-").FullName;
        var model = new FakeChatClient(_ => new ChatResponse(new ChatMessage(ChatRole.Assistant,
        [
            Write("c1", "approved.txt"),
            Write("c2", "rejected.txt")
        ])), _ => Done(), _ => Done());
        var app = ApiTestHost.Build(model: model, workspaceRoot: workspace, approvals: policy,
            beforeTheGate: server => ServerErrors.AnswerAThrow(server, finished), services: (builder, _) =>
            {
                if (broken is { } turn) ServerErrors.BreakTurn(builder.Services, turn);
            });
        await app.StartAsync();
        var client = app.GetTestClient();

        var opening = new CreateSessionRequest(null, null, null, [TestToolset.Files.Wire()]);
        using var opened = await client.PostAsJsonAsync("/v1/sessions", opening);
        using var body = JsonDocument.Parse(await opened.Content.ReadAsStringAsync());
        var chat = new Chat(app, client, body.RootElement.GetProperty("session_id").GetString()!, workspace);

        using var sent =
            await client.PostAsJsonAsync($"{chat.Session}/messages", new SendMessageRequest("write", null));
        return (chat, [.. (await EventsOf(sent)).OfType<ApprovalRequested>()]);
    }

    /// <summary>An answer records it and runs nothing, saying one request still waits.</summary>
    [Test]
    public async Task AnAnswer_IsRecorded_RunsNothing_AndSaysOneWaits()
    {
        var (chat, asked) = await AskedAsync();
        await using var _ = chat;

        using var answered = await chat.AnswerAsync(asked[0].RequestId!, approved: true);
        var receipt = await answered.Content.ReadFromJsonAsync<ApprovalAnswerReceipt>(SessionJson.SnakeCase);

        Assert.Multiple(() =>
        {
            Assert.That(asked, Has.Count.EqualTo(2));
            Assert.That(answered.StatusCode, Is.EqualTo(HttpStatusCode.OK));
            Assert.That(receipt, Is.EqualTo(new ApprovalAnswerReceipt(ApprovalAnswerStatus.Recorded, 1)));
            Assert.That(chat.Wrote("approved.txt"), Is.False, "recording an approval ran the call");
        });
    }

    /// <summary>
    /// A yes for the chat on a call asked about every time is refused with the answers it takes, and the question still
    /// waits for one of them.
    /// </summary>
    [Test]
    public async Task AYesForTheChat_OnACallAskedEachTime_IsRefused_AndAPlainYesIsThenTaken()
    {
        var (chat, asked) = await AskedAsync(new AsksEachTime());
        await using var _ = chat;
        string request = asked[0].RequestId!;

        using var refused = await chat.AnswerForThisChatAsync(request);
        var error = await refused.Content.ReadFromJsonAsync<ApiError>(SessionJson.SnakeCase);
        using var yes = await chat.AnswerAsync(request, approved: true);
        var receipt = await yes.Content.ReadFromJsonAsync<ApprovalAnswerReceipt>(SessionJson.SnakeCase);

        Assert.Multiple(() =>
        {
            Assert.That(asked.Select(question => question.EachTime), Is.EqualTo(new[] { true, true }));
            Assert.That(refused.StatusCode, Is.EqualTo(HttpStatusCode.Conflict));
            Assert.That(error?.Error.Message, Does.Contain(request).And.Contain(
                $"takes only '{ApprovalChoice.Approved.Wire()}' or '{ApprovalChoice.Rejected.Wire()}'"));
            Assert.That(receipt, Is.EqualTo(new ApprovalAnswerReceipt(ApprovalAnswerStatus.Recorded, 1)),
                "the refused answer didn't leave the question waiting");
        });
    }

    /// <summary>A call the host only asks about still takes a yes for the chat.</summary>
    [Test]
    public async Task AYesForTheChat_OnAnUnmarkedCall_IsRecorded()
    {
        var (chat, asked) = await AskedAsync();
        await using var _ = chat;

        using var answered = await chat.AnswerForThisChatAsync(asked[0].RequestId!);

        Assert.Multiple(() =>
        {
            Assert.That(asked.Select(question => question.EachTime), Is.EqualTo(new[] { false, false }));
            Assert.That(answered.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        });
    }

    /// <summary>Going on while a request waits is refused, and nothing runs.</summary>
    [Test]
    public async Task GoingOnWhileOneWaits_IsAConflict_AndRunsNothing()
    {
        var (chat, asked) = await AskedAsync();
        await using var _ = chat;
        using var answered = await chat.AnswerAsync(asked[0].RequestId!, approved: true);
        int turnsBefore = chat.Held.Turns;

        using var goingOn = await chat.ContinueAsync();

        Assert.Multiple(() =>
        {
            Assert.That(goingOn.StatusCode, Is.EqualTo(HttpStatusCode.Conflict));
            Assert.That(chat.Wrote("approved.txt"), Is.False);
            Assert.That(chat.Held.Turns, Is.EqualTo(turnsBefore), "a refused continue took a turn's number");
        });
    }

    /// <summary>With every answer given, going on streams the turn, and only the approved call runs.</summary>
    [Test]
    public async Task EveryAnswerGiven_GoingOnStreamsTheTurn_AndOnlyTheApprovedRuns()
    {
        var (chat, asked) = await AskedAsync();
        await using var _ = chat;
        using var yes = await chat.AnswerAsync(asked[0].RequestId!, approved: true);
        using var no = await chat.AnswerAsync(asked[1].RequestId!, approved: false);

        using var goingOn = await chat.ContinueAsync();
        var events = await EventsOf(goingOn);

        Assert.Multiple(() =>
        {
            Assert.That(goingOn.StatusCode, Is.EqualTo(HttpStatusCode.OK));
            Assert.That(events.OfType<MessageStarted>(), Is.Not.Empty);
            Assert.That(events.OfType<MessageStopped>(), Is.Not.Empty);
            Assert.That(chat.Wrote("approved.txt"), Is.True, "the approved call didn't run");
            Assert.That(chat.Wrote("rejected.txt"), Is.False, "the rejected call ran");
        });
    }

    /// <summary>
    /// The person's answers through the API go on the record of the session when the turn goes on, each naming its
    /// request: the yes as approved and the no as rejected.
    /// </summary>
    [Test]
    public async Task TheAnswers_AreOnTheRecord_WhenTheTurnGoesOn()
    {
        var (chat, asked) = await AskedAsync();
        await using var _ = chat;
        using var yes = await chat.AnswerAsync(asked[0].RequestId!, approved: true);
        using var no = await chat.AnswerAsync(asked[1].RequestId!, approved: false);

        using var goingOn = await chat.ContinueAsync();
        await goingOn.Content.ReadAsStringAsync();

        var answers = InMemoryAuditSink.Shared.Decisions
            .Where(line => line.Session == chat.Id && line.Decided != DecisionKind.Asked);
        Assert.That(answers.Select(line => (line.Decided, line.Request)),
            Is.EqualTo(new[]
            {
                (DecisionKind.Approved, asked[0].RequestId), (DecisionKind.Rejected, asked[1].RequestId)
            }));
    }

    /// <summary>
    /// The answers are kept in the store as a turn of their own, before the turn in which their calls run, so a host
    /// that stops mid-call still has them; the calls' turn doesn't keep them twice.
    /// </summary>
    [Test]
    public async Task TheAnswers_AreKeptAsATurnOfTheirOwn_BeforeTheTurnTheirCallsRunIn()
    {
        var (chat, asked) = await AskedAsync();
        await using var _ = chat;
        using var yes = await chat.AnswerAsync(asked[0].RequestId!, approved: true);
        using var no = await chat.AnswerAsync(asked[1].RequestId!, approved: false);

        using var goingOn = await chat.ContinueAsync();
        await goingOn.Content.ReadAsStringAsync();
        var turns = (await chat.SavedAsync())!.Turns;

        var answers = turns.Where(turn => Holds<ToolApprovalResponseContent>(turn)).ToList();
        var results = turns.Where(turn => Holds<FunctionResultContent>(turn)).ToList();
        Assert.Multiple(() =>
        {
            Assert.That(answers, Has.Count.EqualTo(1), "the answers weren't kept once, on their own");
            Assert.That(answers.Single().Messages, Has.Count.EqualTo(1));
            Assert.That(results, Has.Count.EqualTo(1));
            Assert.That(answers.Single().Number, Is.LessThan(results.Single().Number));
        });
    }

    /// <summary>
    /// A whole set the person sends on with a new message, never going on first, is kept before its calls run too:
    /// every path into the answers keeps them first.
    /// </summary>
    [Test]
    public async Task AWholeSetSentOnByANewMessage_IsKeptBeforeItsCallsRun()
    {
        var (chat, asked) = await AskedAsync();
        await using var _ = chat;
        using var yes = await chat.AnswerAsync(asked[0].RequestId!, approved: true);
        using var no = await chat.AnswerAsync(asked[1].RequestId!, approved: false);

        using var sent = await chat.Client.PostAsJsonAsync($"{chat.Session}/messages",
            new SendMessageRequest("and now?", null));
        await sent.Content.ReadAsStringAsync();
        var turns = (await chat.SavedAsync())!.Turns;

        var answers = turns.Where(turn => Holds<ToolApprovalResponseContent>(turn)).ToList();
        var results = turns.Where(turn => Holds<FunctionResultContent>(turn)).ToList();
        Assert.Multiple(() =>
        {
            Assert.That(chat.Wrote("approved.txt"), Is.True);
            Assert.That(answers, Has.Count.EqualTo(1), "the answers weren't kept once, on their own");
            Assert.That(answers.Single().Messages, Has.Count.EqualTo(1));
            Assert.That(results.Select(turn => turn.Number), Has.All.GreaterThan(answers.Single().Number));
        });
    }

    /// <summary>
    /// A message over a set not yet whole writes every request of it over, and the stream names them, the answered
    /// one too, so a client marks exactly those.
    /// </summary>
    [Test]
    public async Task AMessageOverAnIncompleteSet_NamesEveryRequestItWritesOver()
    {
        var (chat, asked) = await AskedAsync();
        await using var _ = chat;
        using var yes = await chat.AnswerAsync(asked[0].RequestId!, approved: true);

        using var sent = await chat.Client.PostAsJsonAsync($"{chat.Session}/messages",
            new SendMessageRequest("never mind", null));
        var events = await EventsOf(sent);

        Assert.That(events.OfType<ApprovalsWrittenOver>().Single().RequestIds,
            Is.EqualTo(asked.Select(request => request.RequestId)));
    }

    /// <summary>A typed command over a set not yet whole writes nothing over, and the set still waits.</summary>
    [Test]
    public async Task ACommandOverAnIncompleteSet_WritesNothingOver()
    {
        var (chat, asked) = await AskedAsync();
        await using var _ = chat;
        using var yes = await chat.AnswerAsync(asked[0].RequestId!, approved: true);

        using var sent = await chat.Client.PostAsJsonAsync($"{chat.Session}/messages",
            new SendMessageRequest("/usage", null));
        var events = await EventsOf(sent);

        Assert.Multiple(() =>
        {
            Assert.That(events.OfType<ApprovalsWrittenOver>(), Is.Empty);
            Assert.That(chat.Held.Conversation.ApprovalsOutstanding, Is.EqualTo(1));
        });
    }

    /// <summary>
    /// The chat's approvals say where each request stands, as the engine holds it: one answered while its partner
    /// waits, the other waiting, so a client's cards can show the truth after a reload.
    /// </summary>
    [Test]
    public async Task TheApprovals_SayWhereEachRequestStands()
    {
        var (chat, asked) = await AskedAsync();
        await using var _ = chat;
        using var yes = await chat.AnswerAsync(asked[0].RequestId!, approved: true);

        using var read = await chat.Client.GetAsync($"{chat.Session}/approvals");
        var states = await read.Content.ReadFromJsonAsync<ApprovalStatesReply>(SessionJson.SnakeCase);

        Assert.Multiple(() =>
        {
            Assert.That(read.StatusCode, Is.EqualTo(HttpStatusCode.OK));
            Assert.That(states?.Approvals,
                Is.EqualTo(new[]
                {
                    new ApprovalRequestState(asked[0].RequestId!, ApprovalStage.Answered, ApprovalOutcome.Approved),
                    new ApprovalRequestState(asked[1].RequestId!, ApprovalStage.Waiting, null)
                }));
        });
    }

    /// <summary>The approvals of a chat the API doesn't hold are not found.</summary>
    [Test]
    public async Task TheApprovalsOfAnUnknownChat_AreNotFound()
    {
        var (chat, _) = await AskedAsync();
        await using var _ = chat;

        using var read = await chat.Client.GetAsync("/v1/sessions/sess_never/approvals");

        Assert.That(read.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
    }

    /// <summary>The kept turn holds a piece of this kind.</summary>
    private static bool Holds<T>(StoredTurn turn) =>
        turn.Messages.SelectMany(message => message.Contents).OfType<T>().Any();

    /// <summary>
    /// The same answer sent again, or the other answer, is refused and keeps the first, before going on and after.
    /// </summary>
    [Test]
    public async Task ARetriedAnswer_IsRefused_AndTheFirstStands()
    {
        var (chat, asked) = await AskedAsync();
        await using var _ = chat;
        using var first = await chat.AnswerAsync(asked[0].RequestId!, approved: true);
        using var no = await chat.AnswerAsync(asked[1].RequestId!, approved: false);

        using var retried = await chat.AnswerAsync(asked[1].RequestId!, approved: true);
        using var goingOn = await chat.ContinueAsync();
        await goingOn.Content.ReadAsStringAsync();
        using var after = await chat.AnswerAsync(asked[0].RequestId!, approved: true);

        Assert.Multiple(() =>
        {
            Assert.That(retried.StatusCode, Is.EqualTo(HttpStatusCode.Conflict));
            Assert.That(after.StatusCode, Is.EqualTo(HttpStatusCode.Conflict));
            Assert.That(chat.Wrote("rejected.txt"), Is.False, "a retried answer changed the first");
        });
    }

    /// <summary>Two requests to go on at once: one streams the turn, the other is refused.</summary>
    [Test]
    public async Task TwoRequestsToGoOn_AtOnce_GoOnOnce()
    {
        var (chat, asked) = await AskedAsync();
        await using var _ = chat;
        using var yes = await chat.AnswerAsync(asked[0].RequestId!, approved: true);
        using var no = await chat.AnswerAsync(asked[1].RequestId!, approved: false);

        var both = await Task.WhenAll(chat.ContinueAsync(), chat.ContinueAsync());
        foreach (var response in both) await response.Content.ReadAsStringAsync();

        Assert.That(both.Select(response => response.StatusCode),
            Is.EquivalentTo(new[] { HttpStatusCode.OK, HttpStatusCode.Conflict }));
        foreach (var response in both) response.Dispose();
    }

    /// <summary>
    /// A turn that breaks as it goes on, before it streams, is over, so asking again sends the answers.
    /// </summary>
    [Test]
    public async Task GoingOnThatBreaks_LeavesTheChatFree_ToGoOnAgain()
    {
        var (chat, asked) = await AskedAsync(broken: 2);
        await using var _ = chat;
        foreach (var request in asked) (await chat.AnswerAsync(request.RequestId!, approved: true)).Dispose();

        using var broke = await chat.ContinueAsync();
        using var again = await chat.ContinueAsync();
        await again.Content.ReadAsStringAsync();

        Assert.Multiple(() =>
        {
            Assert.That((broke.StatusCode, again.StatusCode),
                Is.EqualTo((HttpStatusCode.InternalServerError, HttpStatusCode.OK)));
            Assert.That(chat.Wrote("approved.txt"), Is.True);
        });
    }

    /// <summary>
    /// Whoever has the error of a going on that broke may ask again at once: it goes on while the server isn't finished
    /// with the broken one yet.
    /// </summary>
    [Test]
    public async Task GoingOnThatBreaks_IsOver_BeforeItsErrorGoesOut()
    {
        var finished = new TaskCompletionSource();
        var (chat, asked) = await AskedAsync(broken: 2, finished: finished.Task);
        await using var _ = chat;
        foreach (var request in asked) (await chat.AnswerAsync(request.RequestId!, approved: true)).Dispose();

        using var broke = await chat.ContinueAsync();
        using var again = await chat.ContinueAsync();
        await again.Content.ReadAsStringAsync();
        finished.SetResult();

        Assert.That((broke.StatusCode, again.StatusCode),
            Is.EqualTo((HttpStatusCode.InternalServerError, HttpStatusCode.OK)));
    }

    /// <summary>
    /// An answer to a request never made is not found, one that says neither yes nor no is refused, and one sent while
    /// the chat is answering waits for it to finish.
    /// </summary>
    [Test]
    public async Task AnUnknownRequest_NoAnswer_OrABusyChat_AreRefused()
    {
        var (chat, asked) = await AskedAsync();
        await using var _ = chat;

        using var unknown = await chat.AnswerAsync("never-asked", approved: true);
        using var neither = await chat.AnswerAsync(asked[0].RequestId!, approved: null);
        Assert.That(chat.Held.TryStartTurn(CancellationToken.None, out var turn), Is.True);
        using var busy = await chat.AnswerAsync(asked[0].RequestId!, approved: true);
        chat.Held.EndTurn(turn);

        Assert.Multiple(() =>
        {
            Assert.That(unknown.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
            Assert.That(neither.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
            Assert.That(busy.StatusCode, Is.EqualTo(HttpStatusCode.Conflict));
        });
    }

    /// <summary>A call that writes this file.</summary>
    private static FunctionCallContent Write(string callId, string file) => new(callId, "WriteWorkspaceFile",
        new Dictionary<string, object?>
        {
            ["relativePath"] = file,
            ["content"] = "written"
        });

    /// <summary>The model says it is done.</summary>
    private static ChatResponse Done() => new(new ChatMessage(ChatRole.Assistant, "done"));

    /// <summary>The events a streamed answer carried, read as a chat reads them.</summary>
    private static async Task<List<SessionEvent>> EventsOf(HttpResponseMessage response)
    {
        var events = new List<SessionEvent>();
        await using var stream = await response.Content.ReadAsStreamAsync();
        await foreach (var streamEvent in SessionStreamReader.ReadAsync(stream, CancellationToken.None))
            events.Add(streamEvent);
        return events;
    }
}
