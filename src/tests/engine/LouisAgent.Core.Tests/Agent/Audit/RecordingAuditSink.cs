using LouisAgent.Core.Audit.Records;
using LouisAgent.Core.Audit.Sinks;

namespace LouisAgent.Core.Tests.Agent.Audit;

/// <summary>
/// A sink that keeps every record it is handed, with how durable it was asked to be, and can refuse as a real one
/// does: not ready at all, or failing the start or the end of a call.
/// </summary>
internal sealed class RecordingAuditSink : IAuditSink
{
    /// <summary>Every record written, in order, with the durability it was written with.</summary>
    public List<(AuditEvent Record, AuditDurability Durability)> Written { get; } = [];

    /// <summary>Whether the sink can take a record at all.</summary>
    public bool Ready { get; set; } = true;

    /// <summary>The stage whose write fails, as a write to a full disk does; none writes every stage.</summary>
    public AuditStage? Fails { get; set; }

    /// <summary>The records alone, in the order they were written.</summary>
    public IEnumerable<AuditEvent> Records => Written.Select(written => written.Record);

    /// <summary>Refuses, as a sink that can't write does.</summary>
    public void EnsureReady()
    {
        if (!Ready) throw new AuditUnavailableException("the audit can't take a record");
    }

    /// <summary>Nothing to recover: the tests here hold no other writer.</summary>
    public Task<int> RecoverAsync(CancellationToken cancellationToken) => Task.FromResult(0);

    /// <summary>Keeps the record, or fails as asked, keeping nothing.</summary>
    public Task WriteAsync(AuditEvent record, AuditDurability durability, CancellationToken cancellationToken)
    {
        EnsureReady();
        if (record.Stage == Fails) throw new AuditUnavailableException("the record couldn't be written");

        Written.Add((record, durability));
        return Task.CompletedTask;
    }
}
