using LouisAgent.Core.Audit.Records;

namespace LouisAgent.Core.Audit.Recovery;

/// <summary>
/// The calls begun and not yet ended among records read in the order they were written: each start is kept by its
/// operation, with where it was read, until an end of that operation closes it, whichever writer wrote the end.
/// </summary>
/// <typeparam name="TPosition">Where a start was read, as its store finds a line again.</typeparam>
internal sealed class OpenCalls<TPosition>
{
    /// <summary>Each open call's start and where it was read, by its operation, in the order the starts came.</summary>
    private readonly OrderedDictionary<string, (AuditEvent.ToolCall Start, TPosition Position)> _open = [];

    /// <summary>The starts with no end read after them, in the order they were written.</summary>
    public IEnumerable<(AuditEvent.ToolCall Start, TPosition Position)> Starts => _open.Values;

    /// <summary>
    /// Reads the next record: a call's start opens its operation, any end of it closes it, and every other record
    /// opens and closes nothing.
    /// </summary>
    public void Read(AuditEvent record, TPosition position)
    {
        if (record is not AuditEvent.ToolCall call) return;
        if (call.Stage == AuditStage.Started) _open.TryAdd(call.Operation, (call, position));
        else _open.Remove(call.Operation);
    }
}
