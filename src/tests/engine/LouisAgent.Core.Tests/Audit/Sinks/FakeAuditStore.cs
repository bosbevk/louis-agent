using LouisAgent.Core.Audit.Integrity;
using LouisAgent.Core.Audit.Platform;
using LouisAgent.Core.Config.Choices;
using LouisAgent.Core.Audit.Records;
using LouisAgent.Core.Audit.Sinks;

namespace LouisAgent.Core.Tests.Audit.Sinks;

/// <summary>
/// A store in memory that keeps the lines it is given after its own end; it can be made to fail, or to hold an
/// append open with its line not yet made, as a store's writer waiting its turn would.
/// </summary>
internal sealed class FakeAuditStore : IAuditStore
{
    /// <summary>The lines appended, in order.</summary>
    public List<AuditLine> Lines { get; } = [];

    /// <summary>The store's own end, which the next line is made after.</summary>
    public ChainTip End { get; set; } = ChainTip.Start;

    /// <summary>How many appends were asked of it.</summary>
    public int Appends { get; private set; }

    /// <summary>Whether the next append throws, as a disk that refuses would.</summary>
    public bool Fails { get; set; }

    /// <summary>Whether the next append is held, its line not made until the test makes it.</summary>
    public bool HoldsNext { get; set; }

    /// <summary>The held append's maker of the line, for the test to call.</summary>
    public Func<ChainTip, AuditLine>? Held { get; private set; }

    /// <inheritdoc />
    public string Where => "memory";

    /// <inheritdoc />
    public string Writer => "writer-in-memory";

    /// <inheritdoc />
    public AuditGuarantee Guarantee => AuditGuarantee.Acknowledged;

    /// <summary>The starts its recovery ends, as if their writers were gone.</summary>
    public List<AuditEvent.ToolCall> GoneStarts { get; } = [];

    /// <summary>Whether the writer's claim fails to be written, as a disk that refuses at the opening would.</summary>
    public bool FailsOnClaim { get; set; }

    /// <summary>Whether this store's writer has stated its claim.</summary>
    public bool Claimed { get; private set; }

    /// <summary>
    /// States the writer's claim the first time, then ends each gone start as unknown after its end and forgets
    /// them; or fails, as the test set.
    /// </summary>
    public Task<int> OpenAsync(Func<AuditEvent, ChainTip, AuditLine> lineOf, CancellationToken cancellationToken)
    {
        if (Fails) throw new IOException("the store refused");

        if (!Claimed)
        {
            var claim = AuditEvent.WriterClaim.Of(DateTimeOffset.UnixEpoch, OsFamily.Other, AuditStoreKind.File, null,
                Guarantee);
            AuditLine claimed = lineOf(claim, End);
            if (FailsOnClaim) throw new IOException("the store refused the claim");
            Keep(claimed);
            Claimed = true;
        }

        foreach (AuditEvent.ToolCall start in GoneStarts) Keep(lineOf(start.UnknownEnd(start.At), End));

        int ended = GoneStarts.Count;
        GoneStarts.Clear();
        return Task.FromResult(ended);
    }

    /// <summary>Appends the line made after its end, or fails, or holds it, as the test set.</summary>
    public Task AppendAsync(Func<ChainTip, AuditLine> lineAfter,
        CancellationToken cancellationToken)
    {
        Appends++;
        cancellationToken.ThrowIfCancellationRequested();
        if (Fails) throw new IOException("the store refused");

        if (HoldsNext)
        {
            HoldsNext = false;
            Held = lineAfter;
            return new TaskCompletionSource().Task;
        }

        Keep(lineAfter(End));
        return Task.CompletedTask;
    }

    /// <summary>Keeps a line, its end now the store's.</summary>
    private void Keep(AuditLine line)
    {
        Lines.Add(line);
        End = line.Tip;
    }
}
