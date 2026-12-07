using LouisAgent.Abstractions.Messages;
using LouisAgent.Core.Audit.Integrity;
using LouisAgent.Core.Audit.Messages;
using LouisAgent.Core.Audit.Messages.Holes;
using LouisAgent.Core.Audit.Platform;
using LouisAgent.Core.Audit.Records;

namespace LouisAgent.Core.Audit.Sinks;

/// <summary>
/// The audit record over a store: each record chained after the store's own end, and after one write fails, no more
/// calls until the process starts again, whichever store holds the lines.
/// </summary>
/// <remarks>
/// Strategy: the chain and the rule that a failed write stops the record are kept here once, and a store (a folder of
/// files, a database) only keeps one writer at a time at its end and makes the line durable. A new store can't get
/// the chain or the stop wrong, since it never writes either.
/// </remarks>
public sealed class ChainedAuditSink(IAuditStore store) : IAuditSink
{
    private volatile string? _brokenBecause;

    /// <summary>What a flushed write is known to give, as the store says.</summary>
    public AuditGuarantee Guarantee => store.Guarantee;

    /// <inheritdoc />
    public void EnsureReady()
    {
        if (_brokenBecause is not { } reason) return;

        var broken = new AuditBrokenHoles(store.Where, reason);
        throw new AuditUnavailableException(MessageText.Format(AuditErrorMessage.AuditBroken, broken));
    }

    /// <inheritdoc />
    public async Task<int> RecoverAsync(CancellationToken cancellationToken)
    {
        int ended = 0;
        await InStoreAsync(async () => ended = await store.RecoverAsync(LineOf, cancellationToken), cancellationToken);
        return ended;
    }

    /// <inheritdoc />
    public Task WriteAsync(AuditEvent record, AuditDurability durability, CancellationToken cancellationToken)
    {
        return InStoreAsync(() => store.AppendAsync(LineAfter, durability, cancellationToken), cancellationToken);

        AuditLine LineAfter(ChainTip end) => LineOf(record, end);
    }

    // Made at the store's end, inside its turn, so a write that failed while this one waited stops it here too.
    // The writer is the store's, whatever the record was handed in with.
    private AuditLine LineOf(AuditEvent record, ChainTip end)
    {
        EnsureReady();
        return AuditEnvelope.Write(end, record with { Writer = store.Writer });
    }

    // The store's work, once the record takes calls; a failure that may have left part of a line stops it for good.
    private async Task InStoreAsync(Func<Task> work, CancellationToken cancellationToken)
    {
        EnsureReady();
        try
        {
            await work();
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (AuditUnavailableException)
        {
            // Stopped before anything was written: by an earlier failure while this one waited in the store, or by a
            // writer recovery can't decide on.
            throw;
        }
        catch (Exception failure)
        {
            // Whatever part of a line may be in the store now, nothing is ever written after it.
            _brokenBecause = failure.Message;
            var failed = new AuditWriteFailedHoles(store.Where, failure.Message);
            throw new AuditUnavailableException(MessageText.Format(AuditErrorMessage.AuditWriteFailed, failed),
                failure);
        }
    }
}
