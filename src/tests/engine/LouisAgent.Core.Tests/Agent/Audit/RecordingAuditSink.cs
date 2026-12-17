using LouisAgent.Core.Audit.Records;
using LouisAgent.Core.Audit.Records.Decisions;
using LouisAgent.Core.Audit.Sinks;

namespace LouisAgent.Core.Tests.Agent.Audit;

/// <summary>
/// A sink that keeps every call and decision it is handed, and can refuse as a real one does: not ready at all, or
/// failing the start or the end of a call, or one kind of decision.
/// </summary>
internal sealed class RecordingAuditSink : IAuditSink
{
    private readonly object _gate = new();

    /// <summary>Every tool call's record written, in order.</summary>
    public List<AuditEvent.ToolCall> Records { get; } = [];

    /// <summary>Every decision's record written, in order.</summary>
    public List<AuditEvent.Decision> Decisions { get; } = [];

    /// <summary>Whether the sink can take a record at all.</summary>
    public bool Ready { get; set; } = true;

    /// <summary>The stage whose write fails, as a write to a full disk does; none writes every stage.</summary>
    public AuditStage? Fails { get; set; }

    /// <summary>
    /// The decision whose line fails, as a record that can't take a write for now does, with every other line still
    /// written; none writes every decision.
    /// </summary>
    public DecisionKind? FailsDecision { get; set; }

    /// <summary>What a test looks at as each decision is written, before it is kept.</summary>
    public Action<AuditEvent.Decision>? OnDecision { get; set; }

    /// <summary>Refuses, as a sink that can't write does.</summary>
    public void EnsureReady()
    {
        if (!Ready) throw new AuditUnavailableException("the audit can't take a record");
    }

    /// <summary>Nothing to open: the tests here hold no other writer, and it states no claim.</summary>
    public Task<int> OpenAsync(CancellationToken cancellationToken) => Task.FromResult(0);

    /// <summary>Keeps the tool call's or the decision's record, or fails as asked, keeping nothing.</summary>
    public Task WriteAsync(AuditEvent record, CancellationToken cancellationToken)
    {
        EnsureReady();
        if (record is AuditEvent.Decision decision)
        {
            if (decision.Decided == FailsDecision)
                throw new AuditUnavailableException("the decision couldn't be written");
            OnDecision?.Invoke(decision);
            lock (_gate) Decisions.Add(decision);
            return Task.CompletedTask;
        }

        if (record is not AuditEvent.ToolCall call) throw new ArgumentException("only a call or a decision here");
        if (call.Stage == Fails) throw new AuditUnavailableException("the record couldn't be written");

        // Two calls at once write from two threads, and a plain list can lose one of them.
        lock (_gate) Records.Add(call);
        return Task.CompletedTask;
    }
}
