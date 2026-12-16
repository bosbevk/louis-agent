using System.Text.Json;
using LouisAgent.Abstractions.Messages;
using LouisAgent.Core.Audit.Integrity;
using LouisAgent.Core.Audit.Messages;
using LouisAgent.Core.Audit.Messages.Holes;
using LouisAgent.Core.Audit.Messages.Holes.Chains;
using LouisAgent.Core.Audit.Messages.Holes.Records;
using LouisAgent.Core.Audit.Platform;
using LouisAgent.Core.Audit.Records;

namespace LouisAgent.Core.Audit.Sinks;

/// <summary>
/// The audit record over a store: each record chained after the store's own end, and after one write fails, or the
/// end goes back below a line this process wrote, no more calls until the process starts again.
/// </summary>
/// <remarks>
/// Strategy: the chain and the rule that a failed write stops the record are kept here once, and a store (a folder of
/// files, a database) only keeps one writer at a time at its end and makes the line durable. A new store can't get
/// the chain or the stop wrong, since it never writes either.
/// </remarks>
public sealed class ChainedAuditSink(IAuditStore store) : IAuditSink
{
    private readonly Lock _gate = new();
    private volatile string? _brokenBecause;
    private long _written;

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
    public async Task<int> OpenAsync(CancellationToken cancellationToken)
    {
        int ended = 0;
        long last = 0;
        await InStoreAsync(async () => ended = await store.OpenAsync(LineAfter, cancellationToken),
            cancellationToken);
        Wrote(last);
        return ended;

        AuditLine LineAfter(AuditEvent record, ChainTip end)
        {
            AuditLine line = LineOf(BytesOf(record), end);
            last = line.Tip.Sequence;
            return line;
        }
    }

    /// <inheritdoc />
    public async Task WriteAsync(AuditEvent record, CancellationToken cancellationToken)
    {
        EnsureReady();
        byte[] bytes = BytesOf(record);

        long made = 0;
        await InStoreAsync(() => store.AppendAsync(LineAfter, cancellationToken), cancellationToken);
        Wrote(made);

        AuditLine LineAfter(ChainTip end)
        {
            AuditLine line = LineOf(bytes, end);
            made = line.Tip.Sequence;
            return line;
        }
    }

    // The record as its line will hold it, under the store's writer whatever writer it was handed in with. A record
    // that can't be written refuses only its own call: nothing reached the store, so the chain is as it was.
    private byte[] BytesOf(AuditEvent record)
    {
        try
        {
            return AuditJson.BytesOf(record with { Writer = store.Writer });
        }
        catch (Exception failure) when (failure is JsonException or NotSupportedException)
        {
            var notWritten = new RecordNotWrittenHoles(record.Subject, failure.Message);
            throw new AuditUnavailableException(MessageText.Format(AuditErrorMessage.RecordNotWritten, notWritten),
                failure);
        }
    }

    // Made at the store's end, inside its turn, so a write that failed while this one waited stops it here too, and
    // an end that went back below a line this process wrote, as a record moved aside leaves it, stops it for good.
    private AuditLine LineOf(byte[] record, ChainTip end)
    {
        EnsureReady();
        long written = Written();
        if (end.Sequence < written)
        {
            var wentBack = new AuditEndWentBackHoles(store.Where, written, end.Sequence);
            string refusal = MessageText.Format(AuditErrorMessage.AuditEndWentBack, wentBack);
            _brokenBecause = refusal;
            throw new AuditUnavailableException(refusal);
        }

        return AuditEnvelope.Write(end, record);
    }

    // The last line this process is known to have written, counted only once the store took it, so a write cancelled
    // after its line was made never looks like an end that went back.
    private long Written()
    {
        lock (_gate) return _written;
    }

    private void Wrote(long sequence)
    {
        lock (_gate) _written = Math.Max(_written, sequence);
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
            // Stopped before anything was sent: by an earlier failure while this one waited in the store, by a read of
            // the store that failed or got no answer in time, or by a writer recovery can't decide on.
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
