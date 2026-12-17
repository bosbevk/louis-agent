using LouisAgent.Abstractions.Logging;
using LouisAgent.Abstractions.Messages;
using LouisAgent.Abstractions.Sessions;
using LouisAgent.Abstractions.Tools.Outcomes;
using LouisAgent.Core.Agent.Audit.Arguments;
using LouisAgent.Core.Agent.Audit.Decisions;
using LouisAgent.Core.Agent.Messages;
using LouisAgent.Core.Agent.Messages.Holes.Audit;
using LouisAgent.Core.Agent.Replay;
using LouisAgent.Core.Agent.Tools;
using LouisAgent.Core.Agent.Turns;
using LouisAgent.Core.Audit.Hashing;
using LouisAgent.Core.Audit.Records;
using LouisAgent.Core.Audit.Records.Attribution;
using LouisAgent.Core.Audit.Records.Decisions;
using LouisAgent.Core.Audit.Sinks;
using LouisAgent.Core.Config.Limits;
using LouisAgent.Core.Logging;
using LouisAgent.Core.Usage.Records;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging;

namespace LouisAgent.Core.Agent.Audit;

/// <summary>
/// A tool whose every call goes through the audit record. A read runs only once the sink can take its record, and
/// an effect only once its start is on the disk; if a call's end can't be written, the model isn't handed its result.
/// </summary>
/// <remarks>
/// Decorator (Gang of Four), on Microsoft.Extensions.AI's <see cref="DelegatingAIFunction"/>, as the replay recorder
/// is: the registry wraps each tool once, so every route that calls a tool through it is recorded, and the tool, its
/// name and its schema are the same to the model.
/// </remarks>
/// <seealso href="https://refactoring.guru/design-patterns/decorator">Refactoring.Guru: Decorator</seealso>
public sealed class AuditedTool(
    AIFunction inner,
    IAuditSink sink,
    AuditHashKey hashKey,
    HostLimits limits,
    TimeProvider clock)
    : DelegatingAIFunction(inner)
{
    /// <summary>The warning for a call the record took no line for.</summary>
    private static readonly ILogger Log = AgentLogging.For<AuditedTool>();

    /// <summary>The tool, audited around; a tool that is only declared, and never run here, stays as it is.</summary>
    public static AITool Around(AITool tool, IAuditSink sink, AuditHashKey hashKey, HostLimits limits,
        TimeProvider clock) =>
        tool is AIFunction function ? new AuditedTool(function, sink, hashKey, limits, clock) : tool;

    /// <summary>The key this tool's records hash their values under.</summary>
    internal AuditHashKey HashKey => hashKey;

    /// <summary>The tool it audits.</summary>
    internal AIFunction Inner => InnerFunction;

    /// <summary>The audit around a tool, through every wrapper put around it since; none when it has none.</summary>
    internal static AuditedTool? Inside(AITool tool) => tool.GetService<AuditedTool>();

    /// <summary>
    /// Writes a decision about the model's call to this tool before anything it allows runs, its arguments kept as
    /// the call's own line would keep them. A decision the record can't take throws, so what it would allow stops.
    /// </summary>
    internal async Task DecideAsync(DecisionKind decided, string? call, string? request, AIFunctionArguments arguments,
        CancellationToken cancellationToken)
    {
        (AuditArguments kept, AuditHashKey key) = KeepArguments(arguments);
        var tool = new KeptToolName(Name, Hash: null);
        AuditEvent.Decision decision = DecisionOf(tool, decided, call, request, kept, key, clock.GetUtcNow());
        await sink.WriteAsync(decision, cancellationToken);
    }

    /// <summary>
    /// Leaves in the log why the record took no line for a call to this tool, since the model is only told that the
    /// audit is unavailable.
    /// </summary>
    internal void WarnNotRecorded(AuditUnavailableException failure)
    {
        var notRecorded = new CallNotRecordedHoles(Name, failure.Message);
        Log.Log(LogLevel.Warning, AgentLogMessage.CallNotRecorded, notRecorded);
    }

    /// <summary>
    /// A decision's line about a call in the running turn, with its arguments as kept, and who it was for and what
    /// decided it.
    /// </summary>
    internal static AuditEvent.Decision DecisionOf(KeptToolName tool, DecisionKind decided, string? call,
        string? request, AuditArguments kept, AuditHashKey key, DateTimeOffset at)
    {
        UsageScope? turn = UsageScope.Current;
        // A decision is made under the turn's policy, never a person's answer, even about a call they approved.
        return new AuditEvent.Decision(turn?.Session, turn?.Turn, turn?.Host, call, request, tool.Readable, decided,
            FirstRequest: null, TakeAttribution(turn, call: null), kept.Declared, key.Id, at)
        {
            ToolHash = tool.Hash,
            Undeclared = kept.Undeclared
        };
    }

    /// <summary>
    /// The key a call's values hash under in this turn: the one made for this process in a visitor's, since a visitor
    /// agreed to nothing readable being kept, so no lasting key ever reaches their values; else the record's own.
    /// </summary>
    internal static AuditHashKey KeyFor(AuditHashKey recordKey) =>
        TurnIdentity.Current?.IsVisitor ?? false ? AuditHashKey.Process : recordKey;

    /// <summary>Whether this audits that tool, itself or the recording around it.</summary>
    internal bool Wraps(AITool tool) =>
        ReferenceEquals(InnerFunction, tool) || InnerFunction is RecordedTool recorded && recorded.Wraps(tool);

    /// <summary>Runs the call between its records, and hands on its result or its exception as they were.</summary>
    protected override async ValueTask<object?> InvokeCoreAsync(AIFunctionArguments arguments,
        CancellationToken cancellationToken)
    {
        AuditEvent.ToolCall start = BuildStart(ToolEffect.Of(this), arguments);
        bool readOnly = start.Effect.ReadOnly;
        // A call played back from a recording never runs, so nothing is started that could be left open: its one
        // record is its end.
        string? playedBack = InnerFunction is RecordedTool recorded ? recorded.PlayingBack() : null;

        // A sink that can't take the call's record, or an effect's start that can't reach the disk, leaves the tool
        // unrun, and the model reads that the audit is unavailable rather than that the tool failed.
        try
        {
            sink.EnsureReady();
            if (!readOnly && playedBack is null)
                await sink.WriteAsync(start, cancellationToken);
        }
        catch (AuditUnavailableException failure)
        {
            WarnNotRecorded(failure);
            var refused = new AuditUnavailableHoles(Name);
            return MessageText.Format(AgentToolMessage.AuditUnavailable, refused);
        }

        // An effect cut off at its time limit still answers with text, so the code that cut it off says so here.
        using var effect = EffectOutcome.Watch();
        object? result;
        try
        {
            result = await base.InvokeCoreAsync(arguments, cancellationToken);
        }
        catch (Exception thrown)
        {
            // The tool's own failure comes through as it was, unless its end can't be recorded.
            AuditOutcome failed = CallOutcome.Of(thrown, readOnly);
            if (await TryEndAsync(start, JudgeOutcome(failed, playedBack, thrown), playedBack) is { } lost)
                return lost;
            throw;
        }

        AuditOutcome returned = CallOutcome.Returned(readOnly, effect.IsUnknown);
        return await TryEndAsync(start, JudgeOutcome(returned, playedBack), playedBack) ?? result;
    }

    /// <summary>
    /// What became of a call: as it ran, or played back when the recording answered it. A call the recording never
    /// saw had nothing played back and didn't run, so it failed.
    /// </summary>
    private static AuditOutcome JudgeOutcome(AuditOutcome ran, string? playedBack, Exception? thrown = null) =>
        (playedBack, thrown) switch
        {
            (null, _) => ran,
            (_, ToolReplayMissException) => AuditOutcome.Failed,
            _ => AuditOutcome.PlayedBack,
        };

    /// <summary>
    /// Writes the call's end, naming the recording a played-back call came from, on the disk before anything is
    /// handed on, or says what the model reads instead when it can't be written. The end is written even when the
    /// call was cancelled, since the record needs it.
    /// </summary>
    private async Task<string?> TryEndAsync(AuditEvent.ToolCall start, AuditOutcome outcome, string? recording)
    {
        AuditEvent.ToolCall end = start with
        {
            Stage = AuditStage.Ended,
            Outcome = outcome,
            At = clock.GetUtcNow(),
            Recording = recording
        };
        try
        {
            await sink.WriteAsync(end, CancellationToken.None);
            return null;
        }
        catch (AuditUnavailableException failure)
        {
            WarnNotRecorded(failure);
            return start.Effect.ReadOnly ? MessageText.Format(AgentToolMessage.AuditResultWithheld) : DescribeUnknown();
        }
    }

    /// <summary>What the model reads of an effect whose outcome the record lost: unknown, not to be repeated.</summary>
    private string DescribeUnknown()
    {
        var unknown = new AuditOutcomeUnknownHoles(Name);
        return MessageText.Format(AgentToolMessage.AuditOutcomeUnknown, unknown);
    }

    /// <summary>
    /// The call's start: a new operation, named by the model's call and the turn it runs in, with its arguments as
    /// the record may keep them, and who ran it under what. Building it spends a running call's approval.
    /// </summary>
    private AuditEvent.ToolCall BuildStart(ToolEffect effect, AIFunctionArguments arguments)
    {
        UsageScope? turn = UsageScope.Current;
        // A function no method of ours made carries no effect, so the worst case was assumed for it.
        EffectSource source = ToolEffect.IsCarriedBy(this) ? EffectSource.Declared : EffectSource.Assumed;
        var audited = new AuditEffect(effect.ReadOnly, effect.Destructive, effect.Idempotent, effect.OpenWorld,
            source);
        (AuditArguments kept, AuditHashKey key) = KeepArguments(arguments);

        return new AuditEvent.ToolCall(
            Operation: Guid.NewGuid().ToString("N"),
            Call: ModelCallId,
            Tool: Name,
            Effect: audited,
            Arguments: kept.Declared,
            HashKeyId: key.Id,
            Stage: AuditStage.Started,
            Outcome: null,
            Session: turn?.Session,
            Turn: turn?.Turn,
            Host: turn?.Host,
            Attribution: TakeAttribution(turn, FunctionInvokingChatClient.CurrentContext?.CallContent),
            At: clock.GetUtcNow())
        { Undeclared = kept.Undeclared };
    }

    /// <summary>The model's id for the call being made, when a model's tool loop is making it.</summary>
    internal static string? ModelCallId => FunctionInvokingChatClient.CurrentContext?.CallContent.CallId;

    /// <summary>A call's arguments as the record may keep them, and the key their values hash under.</summary>
    private (AuditArguments Kept, AuditHashKey Key) KeepArguments(AIFunctionArguments arguments)
    {
        // A visitor's every value is hashed, under the process's key, so nothing of theirs is kept readable.
        bool visitor = TurnIdentity.Current?.IsVisitor ?? false;
        AuditHashKey key = KeyFor(hashKey);
        AuditArgumentRules? rules = visitor ? null : AuditArgumentRules.Of(this);
        return (AuditArguments.Of(this, arguments, rules, key, limits), key);
    }

    /// <summary>
    /// Who a call in this turn is made by, for whom, under what, and why the turn ran. A decision names no call and
    /// spends nothing; a running call's own approval is spent here, as its start is built.
    /// </summary>
    private static AuditAttribution TakeAttribution(UsageScope? turn, FunctionCallContent? call)
    {
        // Whom the call is for, as its host named it when the call came, in a turn or not.
        AuditPrincipal principal = AuditPrincipal.Of(TurnIdentity.Current, TurnPrincipal.Current, turn?.Tags.Visitor);
        // A call made with no turn running, as the MCP server makes it, had no tool loop and no policy in front of it.
        AuditAttribution authority = TurnTools.Current?.Authority.TakeAttributionFor(principal, call)
                                     ?? AuditAttribution.Ungated with { Principal = principal };
        // Why the turn ran, as its host set it on the turn's scope; never the session's id in its place.
        return authority with { Cause = turn?.Tags.Cause };
    }
}
