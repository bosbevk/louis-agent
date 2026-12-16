using System.Net.ServerSentEvents;
using System.Runtime.CompilerServices;
using LouisAgent.Abstractions.Messages;
using LouisAgent.Abstractions.Tools;
using LouisAgent.Api.Config.Limits;
using LouisAgent.Api.Sessions;
using LouisAgent.Api.Sessions.Store;
using LouisAgent.Api.Sessions.Store.Records;
using LouisAgent.Choices;
using LouisAgent.Core.Agent;
using LouisAgent.Core.Agent.Messages;
using LouisAgent.Core.Config.Limits;
using LouisAgent.Core.Prompting.Providers;
using LouisAgent.Core.Sessions.SubSessions;
using LouisAgent.Core.Usage.Records;
using Microsoft.Extensions.AI;

namespace LouisAgent.Api.Tests.Sessions.Streaming;

/// <summary>
/// A client that leaves while a subagent's work is still streaming leaves in the middle of one of the turn's steps.
/// The chat still keeps what the turn did, and takes its next message only once that is saved.
/// </summary>
public class LeftMidStepTests
{
    /// <summary>The chat's id.</summary>
    private const string ChatId = "sess_left";

    /// <summary>The event a subagent's work reaches the chat as.</summary>
    private const string SubSessionType = "sub_session";

    /// <summary>How long a test waits for what should happen at once, before it fails instead of hanging.</summary>
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(20);

    /// <summary>A client leaving during a subagent's events finds the turn stored as the chat holds it.</summary>
    [Test]
    public async Task LeavingDuringASubagentsEvents_SavesTheTurn()
    {
        var chat = new LeftChat(Calls(nameof(AskingTools.AskUntilStopped)));
        var events = await chat.ReadToTheSubagentAsync();

        var escaped = await EscapedAsync(events);

        string closed = MessageText.Format(AgentToolMessage.CallInterrupted);
        Assert.Multiple(() =>
        {
            Assert.That(escaped, Is.Null, "leaving failed");
            Assert.That(chat.Stored, Is.EqualTo(new[] { "user: ask", "assistant: calls c1", $"tool: c1 = {closed}" }));
            Assert.That(chat.Stored, Is.EqualTo(chat.Held));
            Assert.That(chat.Session.IsBusy, Is.False, "the chat stayed busy");
        });
    }

    /// <summary>
    /// A tool that doesn't stop when it is asked to keeps the chat busy until it returns, and its real result is
    /// saved before the chat is let go.
    /// </summary>
    [Test]
    public async Task AToolThatWontStop_KeepsTheChatBusyUntilTheTurnIsSaved()
    {
        var chat = new LeftChat(Calls(nameof(AskingTools.AskToTheEnd)));
        var events = await chat.ReadToTheSubagentAsync();

        var leaving = EscapedAsync(events);
        bool busyWhileItRan = chat.Session.IsBusy;
        bool leftWhileItRan = leaving.IsCompleted;
        bool askedToStop = chat.Turn.IsCancellationRequested;
        chat.Tools.Answer.SetResult("the tests pass");
        var escaped = await leaving;

        Assert.Multiple(() =>
        {
            Assert.That(askedToStop, Is.True, "the turn wasn't asked to stop");
            Assert.That(busyWhileItRan, Is.True, "the chat was let go while its tool ran");
            Assert.That(leftWhileItRan, Is.False, "leaving didn't wait for the tool");
            Assert.That(escaped, Is.Null, "leaving failed");
            Assert.That(chat.Stored,
                Is.EqualTo(new[] { "user: ask", "assistant: calls c1", "tool: c1 = the tests pass" }));
            Assert.That(chat.Stored, Is.EqualTo(chat.Held));
            Assert.That(chat.Store.BusyAtTheSave, Is.True, "the chat was let go before its turn was saved");
            Assert.That(chat.Session.IsBusy, Is.False, "the chat stayed busy");
        });
    }

    /// <summary>A step that fails as the client leaves hides neither the save nor what ran before it.</summary>
    [Test]
    public async Task AStepThatFailsAsTheClientLeaves_StillSavesTheTurn()
    {
        var chat = new LeftChat(new FailsWhenStopped(Calls(nameof(AskingTools.Look))));
        var events = await chat.ReadToTheSubagentAsync();

        var escaped = await EscapedAsync(events);

        Assert.Multiple(() =>
        {
            Assert.That(escaped, Is.Null, "leaving failed");
            Assert.That(chat.Stored, Is.EqualTo(new[] { "user: ask", "assistant: calls c1", "tool: c1 = empty" }));
            Assert.That(chat.Stored, Is.EqualTo(chat.Held));
            Assert.That(chat.Session.IsBusy, Is.False, "the chat stayed busy");
        });
    }

    /// <summary>A model that calls this tool.</summary>
    private static FakeChatClient Calls(string tool) =>
        new(_ => new ChatResponse(new ChatMessage(ChatRole.Assistant, [new FunctionCallContent("c1", tool)])));

    /// <summary>Leaves the stream, as a client that goes away does, and gives back what failed, if anything.</summary>
    private static async Task<Exception?> EscapedAsync(IAsyncEnumerator<SseItem<string>> events)
    {
        try
        {
            await events.DisposeAsync().AsTask().WaitAsync(Patience);
            return null;
        }
        catch (Exception ex)
        {
            return ex;
        }
    }

    /// <summary>One event of a subagent's work, as the delegation tools report it.</summary>
    private static void ReportSubagentsWork() =>
        SubSessionFeed.Report(new SubSessionEvent("c1", "reviewer", "ping", "{}"));

    /// <summary>One chat with its engine, its store and the turn its client leaves.</summary>
    private sealed class LeftChat
    {
        /// <summary>The tools the model calls.</summary>
        public AskingTools Tools { get; } = new();

        /// <summary>Where the chat is kept.</summary>
        public WatchingStore Store { get; } = new();

        /// <summary>The chat.</summary>
        public AgentSession Session { get; }

        /// <summary>The turn's cancellation, as the client's request holds it.</summary>
        public CancellationTokenSource Turn { get; private set; } = null!;

        /// <summary>The messages the turn added to the chat, the system prompt left out.</summary>
        public IReadOnlyList<string> Held => [.. Session.Conversation.Messages.Skip(1).Select(Line)];

        /// <summary>The messages the store holds for the chat.</summary>
        public IReadOnlyList<string> Stored => [.. Store.Kept.SelectMany(turn => turn.Messages).Select(Line)];

        /// <summary>Opens a chat on this model.</summary>
        public LeftChat(IChatClient model)
        {
            var engine = AgentEngine.CreateBuilder(new CompositeSkillProvider(), model, TestPaths.Agent(),
                    new EngineLimits())
                .WithToolsets([Tools]).WithAudit(InMemoryAuditSink.Shared).Build();
            Session = new AgentSession(ChatId, engine, [TestToolset.Web.Wire()], 0, UsageTags.None,
                new SubSessionRegistry(new DelegationLimits()), new ApiLimits());
            Store.Watched = Session;
        }

        /// <summary>Asks, and reads the turn up to its subagent's first event, while that step still runs.</summary>
        public async Task<IAsyncEnumerator<SseItem<string>>> ReadToTheSubagentAsync()
        {
            Assert.That(Session.TryStartTurn(CancellationToken.None, out var turn), Is.True);
            Turn = turn;
            var save = new TurnSave(Store, Session.Conversation.Messages.Count, new Dictionary<string, string>());
            var events = TurnStream.StreamTurnAsync(Session.Engine, Session, "ask", turn, save: save)
                .GetAsyncEnumerator();

            while (await events.MoveNextAsync().AsTask().WaitAsync(Patience))
                if (events.Current.EventType == SubSessionType)
                    return events;
            throw new AssertionException("the turn ended before its subagent's event");
        }

        /// <summary>One message as a line: who said it, and its words, its call or its result.</summary>
        private static string Line(ChatMessage message) =>
            $"{message.Role}: {string.Join(" ", message.Contents.Select(content => content switch
            {
                FunctionCallContent call => $"calls {call.CallId}",
                FunctionResultContent result => $"{result.CallId} = {result.Result}",
                _ => content.ToString(),
            }))}";
    }

    /// <summary>Tools that show a subagent's work while they run, each ending its own way.</summary>
    private sealed class AskingTools
    {
        /// <summary>What <see cref="AskToTheEnd"/> answers, once the test gives it.</summary>
        internal TaskCompletionSource<string> Answer { get; } =
            new(TaskCreationOptions.RunContinuationsAsynchronously);

        /// <summary>Works until it is asked to stop.</summary>
        [System.ComponentModel.Description("Asks an agent")]
        [ToolEffect(ReadOnly = true, Idempotent = true, OpenWorld = false)]
        public async Task<string> AskUntilStopped(CancellationToken cancellationToken)
        {
            ReportSubagentsWork();
            await Task.Delay(Timeout.Infinite, cancellationToken);
            return "never";
        }

        /// <summary>Works to its end, whoever asks it to stop.</summary>
        [System.ComponentModel.Description("Asks an agent and waits")]
        [ToolEffect(ReadOnly = true, Idempotent = true, OpenWorld = false)]
        public async Task<string> AskToTheEnd()
        {
            ReportSubagentsWork();
            return await Answer.Task;
        }

        /// <summary>Answers at once, with no subagent.</summary>
        [System.ComponentModel.Description("Looks")]
        [ToolEffect(ReadOnly = true, Idempotent = true, OpenWorld = false)]
        public string Look() => "empty";
    }

    /// <summary>
    /// A model whose second request shows a subagent's work and then breaks, rather than stops, when it is cancelled.
    /// The first request is the scripted model's.
    /// </summary>
    private sealed class FailsWhenStopped(IChatClient first) : IChatClient
    {
        /// <summary>How many streams were asked for.</summary>
        private int _streams;

        /// <summary>The first model's answer.</summary>
        public Task<ChatResponse> GetResponseAsync(IEnumerable<ChatMessage> messages, ChatOptions? options = null,
            CancellationToken cancellationToken = default) =>
            first.GetResponseAsync(messages, options, cancellationToken);

        /// <summary>The first stream as the first model streams it; the second waits, then breaks.</summary>
        public async IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(IEnumerable<ChatMessage> messages,
            ChatOptions? options = null, [EnumeratorCancellation] CancellationToken cancellationToken = default)
        {
            if (++_streams == 1)
            {
                await foreach (var update in first.GetStreamingResponseAsync(messages, options, cancellationToken))
                    yield return update;
                yield break;
            }

            ReportSubagentsWork();
            var stopped = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            await using var _ = cancellationToken.Register(stopped.SetResult);
            await stopped.Task;
            throw new InvalidOperationException("the connection broke");
        }

        /// <summary>No services.</summary>
        public object? GetService(Type serviceType, object? serviceKey = null) => null;

        /// <summary>Holds nothing to let go of.</summary>
        public void Dispose()
        {
        }
    }

    /// <summary>A store that remembers the turns it was given, and whether the chat was still busy then.</summary>
    private sealed class WatchingStore : ISessionStore
    {
        /// <summary>The chat whose turns come here.</summary>
        public AgentSession? Watched { get; set; }

        /// <summary>The turns kept, in order.</summary>
        public List<StoredTurn> Kept { get; } = [];

        /// <summary>Whether the chat was still busy as its turn was saved.</summary>
        public bool BusyAtTheSave { get; private set; }

        /// <summary>Keeps nothing of how a chat opened.</summary>
        public Task SaveOpeningAsync(StoredSession session, CancellationToken cancellationToken = default) =>
            Task.CompletedTask;

        /// <summary>Keeps the turn, and looks whether the chat is busy.</summary>
        public Task AppendTurnAsync(string sessionId, StoredTurn turn, CancellationToken cancellationToken = default)
        {
            BusyAtTheSave = Watched is { IsBusy: true };
            Kept.Add(turn);
            return Task.CompletedTask;
        }

        /// <summary>No chat is read back here.</summary>
        public Task<SavedSession?> LoadAsync(string sessionId, CancellationToken cancellationToken = default) =>
            Task.FromResult<SavedSession?>(null);

        /// <summary>No chat is forgotten here.</summary>
        public Task DeleteAsync(string sessionId, CancellationToken cancellationToken = default) => Task.CompletedTask;
    }
}
