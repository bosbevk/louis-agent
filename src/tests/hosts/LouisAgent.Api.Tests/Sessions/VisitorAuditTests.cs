using System.Text.Json;
using LouisAgent.Abstractions.Sessions;
using LouisAgent.Abstractions.Tools;
using LouisAgent.Abstractions.Tools.Audit;
using LouisAgent.Api.Config.Limits;
using LouisAgent.Api.Endpoints.Routing;
using LouisAgent.Api.Sessions;
using LouisAgent.Api.Sessions.Streaming;
using LouisAgent.Core.Agent;
using LouisAgent.Core.Audit.Hashing;
using LouisAgent.Core.Audit.Records;
using LouisAgent.Core.Audit.Records.Arguments;
using LouisAgent.Core.Config;
using LouisAgent.Core.Config.Limits;
using LouisAgent.Core.Prompting.Providers;
using LouisAgent.Core.Sessions.SubSessions;
using LouisAgent.Core.Usage.Records;
using Microsoft.Extensions.AI;

namespace LouisAgent.Api.Tests.Sessions;

/// <summary>
/// What the audit keeps of a call follows whose turn it is in the API: a session the visitor's door opened, and every
/// session opened under it here or on a peer, since each carries the door's tag, hashes every value under the key
/// made for the process; an owner's keeps its marked values readable under the key the host set.
/// </summary>
public class VisitorAuditTests
{
    /// <summary>A key every run makes alike, set as the host's own.</summary>
    private static readonly string ConfiguredKey = Convert.ToBase64String(new byte[32]);

    /// <summary>
    /// A visitor's call, in the session the door opened or in one opened under it, here or as a peer receives it,
    /// is hashed whole under the process key; an owner's and an eval's keep the marked branch and flag.
    /// </summary>
    [TestCase(OpenDoor.LedgerService, 0, true)]
    [TestCase(OpenDoor.LedgerService, 1, true)]
    [TestCase(null, 0, false)]
    [TestCase("eval", 1, false)]
    public async Task ACallsValues_FollowWhoseTurnItIs(string? service, int depth, bool visitor)
    {
        var sink = new InMemoryAuditSink();
        var (engine, options) = EngineOver(sink, new NoteTools());
        var session = new AgentSession("sess_audit", engine, [], depth, new UsageTags(null, null, service),
            new SubSessionRegistry(new DelegationLimits()), new ApiLimits(), who: new TurnIdentity("shop", true));

        await RunTurnAsync(engine, session);

        AuditEvent.ToolCall line = sink.Records.Single(record => record.Tool == nameof(NoteTools.Note));
        AuditHashKey key = visitor ? AuditHashKey.Process : AuditHashKey.Of(options);
        Assert.Multiple(() =>
        {
            Assert.That(line.HashKeyId, Is.EqualTo(key.Id));
            Assert.That(line.Arguments, Is.EqualTo(visitor ? Hashed() : Readable()));
        });
    }

    /// <summary>
    /// Work a visitor's turn starts in the background, as a lookup agent's or a nested ask's tool calls run, keeps
    /// the visitor's mark, so none of its values switches to the host's key.
    /// </summary>
    [Test]
    public async Task NestedWorkInAVisitorsTurn_StaysTheVisitors()
    {
        var sink = new InMemoryAuditSink();
        var nested = new NestedTools();
        var (engine, _) = EngineOver(sink, nested, nameof(NestedTools.Ask));
        nested.Inner = engine.Tools.Single(tool => tool.Name == nameof(NestedTools.Note)) as AIFunction;
        var session = new AgentSession("sess_nested", engine, [], 0,
            new UsageTags(null, null, OpenDoor.LedgerService), new SubSessionRegistry(new DelegationLimits()),
            new ApiLimits(), who: new TurnIdentity("shop", true));

        await RunTurnAsync(engine, session);

        Assert.That(sink.Records.Where(record => record.Tool == nameof(NestedTools.Note))
            .Select(record => record.HashKeyId), Is.Not.Empty.And.All.EqualTo(AuditHashKey.Process.Id));
    }

    /// <summary>A visitor's turn's ambience sets the turn's identity from the session, for the turn only.</summary>
    [Test]
    public void TheTurnsAmbience_SetsTheVisitorsIdentity_ForTheTurnOnly()
    {
        var (engine, _) = EngineOver(new InMemoryAuditSink(), new NoteTools());
        var session = new AgentSession("sess_ambience", engine, [], 0,
            new UsageTags(null, null, OpenDoor.LedgerService), new SubSessionRegistry(new DelegationLimits()),
            new ApiLimits(), who: new TurnIdentity("shop", true));

        TurnIdentity? inside;
        using (var usage = UsageScope.Begin(host: "api", session: "sess_ambience", turn: 1))
        using (TurnAmbience.Enter(session, usage, principal: null, _ => { }))
            inside = TurnIdentity.Current;

        Assert.Multiple(() =>
        {
            Assert.That(inside?.IsVisitor, Is.True);
            Assert.That(TurnIdentity.Current, Is.Null);
        });
    }

    /// <summary>An engine on the host's configured key, whose model calls the tool named, then answers.</summary>
    private static (AgentEngine Engine, AgentOptions Options) EngineOver(InMemoryAuditSink sink, object tools,
        string tool = nameof(NoteTools.Note))
    {
        var options = TestPaths.Agent();
        options.AuditHashKey = ConfiguredKey;
        int asked = 0;
        var model = new FakeChatClient(_ => Interlocked.Increment(ref asked) == 1
            ? new ChatResponse(new ChatMessage(ChatRole.Assistant, [new FunctionCallContent("call-1", tool, Sent())]))
            : new ChatResponse(new ChatMessage(ChatRole.Assistant, "Done.")));
        var engine = AgentEngine.CreateBuilder(new CompositeSkillProvider(), model, options, new EngineLimits())
            .WithToolsets([tools]).WithUsage(new ListUsageSink()).WithAudit(sink).Build();
        return (engine, options);
    }

    /// <summary>Runs one turn of the session, through the API's own stream.</summary>
    private static async Task RunTurnAsync(AgentEngine engine, AgentSession session)
    {
        Assert.That(session.TryStartTurn(CancellationToken.None, out var turn), Is.True);
        await foreach (var _ in TurnStream.StreamTurnAsync(engine, session, "Note it", turn))
        {
        }
    }

    /// <summary>The arguments the model sends, as the chat client hands them on: JSON elements.</summary>
    private static Dictionary<string, object?> Sent() =>
        JsonSerializer.Deserialize<Dictionary<string, object?>>("""{"branch":"main","force":true}""")!;

    /// <summary>The marked branch and flag, kept readable.</summary>
    private static AuditArgument[] Readable() =>
    [
        new("branch", AuditValueKind.Text, Value: "main"),
        new("force", AuditValueKind.Boolean, Value: "true")
    ];

    /// <summary>The marked branch and flag, hashed under the process key.</summary>
    private static AuditArgument[] Hashed() =>
    [
        new("branch", AuditValueKind.Text, Hash: AuditHashKey.Process.Hash("main"u8), Bytes: 4),
        new("force", AuditValueKind.Boolean, Hash: AuditHashKey.Process.Hash("true"u8))
    ];

    /// <summary>A note-taking tool whose branch and flag are marked readable.</summary>
    private sealed class NoteTools
    {
        /// <summary>Takes a note.</summary>
        [ToolEffect(ReadOnly = true, OpenWorld = false)]
        public string Note([ReadableInAudit] string branch, [ReadableInAudit] bool force) => $"{branch} {force}";
    }

    /// <summary>A tool that, asked, takes a note in work of its own, as a nested agent would.</summary>
    private sealed class NestedTools
    {
        /// <summary>The audited note, once the engine holds it; not public, as each public member is a tool.</summary>
        internal AIFunction? Inner;

        /// <summary>Asks for a note to be taken, in the background.</summary>
        [ToolEffect(ReadOnly = true, OpenWorld = false)]
        public async Task<string> Ask() =>
            await Task.Run(async () => (await Inner!.InvokeAsync(new AIFunctionArguments(Sent())))?.ToString() ?? "");

        /// <summary>Takes a note.</summary>
        [ToolEffect(ReadOnly = true, OpenWorld = false)]
        public string Note([ReadableInAudit] string branch, [ReadableInAudit] bool force) => $"{branch} {force}";
    }
}
