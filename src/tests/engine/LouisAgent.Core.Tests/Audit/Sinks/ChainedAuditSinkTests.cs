using System.Text.Json;
using LouisAgent.Core.Audit.Integrity;
using LouisAgent.Core.Audit.Records;
using LouisAgent.Core.Audit.Records.Attribution;
using LouisAgent.Core.Audit.Sinks;

namespace LouisAgent.Core.Tests.Audit.Sinks;

/// <summary>
/// What every store shares: a record is chained after the store's own end, a failed write stops the sink until its
/// process starts again, and a cancelled one doesn't.
/// </summary>
public class ChainedAuditSinkTests
{
    private static readonly AuditEvent.ToolCall Started = new("op-1", "call-1", "GitPush",
        new AuditEffect(ReadOnly: false, Destructive: true, Idempotent: false, OpenWorld: true,
            Source: EffectSource.Declared), [], "5f1a0c3b9d2e4a68", AuditStage.Started,
        Outcome: null, "s-1", 1, "api", AuditAttribution.Ungated,
        new DateTimeOffset(2026, 12, 7, 10, 0, 0, TimeSpan.Zero));

    /// <summary>The record goes on after the store's own end, whatever the sink saw before.</summary>
    [Test]
    public async Task ARecord_IsChainedAfterTheStoresOwnEnd()
    {
        var end = new ChainTip(5, ChainHash.Of("an earlier line"u8));
        var store = new FakeAuditStore { End = end };

        await new ChainedAuditSink(store).WriteAsync(Started, CancellationToken.None);

        AuditLine line = store.Lines.Single();
        Assert.Multiple(() =>
        {
            Assert.That(line.Envelope.Sequence, Is.EqualTo(6));
            Assert.That(line.Envelope.Previous, Is.EqualTo(end.Hash));
            Assert.That(JsonSerializer.Deserialize<AuditEvent>(line.RecordBytes, AuditJson.Options),
                Is.EqualTo(Started with { Writer = store.Writer }));
        });
    }

    /// <summary>A line names the store's writer, whatever writer its record was handed in with.</summary>
    [Test]
    public async Task ALine_NamesTheStoresWriter()
    {
        var store = new FakeAuditStore();

        await new ChainedAuditSink(store).WriteAsync(Started with { Writer = "someone-else" },
            CancellationToken.None);

        AuditEvent? written =
            JsonSerializer.Deserialize<AuditEvent>(store.Lines.Single().RecordBytes, AuditJson.Options);
        Assert.That(written?.Writer, Is.EqualTo(store.Writer));
    }

    /// <summary>A failed write stops the sink: it says why, refuses the next call, asks the store no more.</summary>
    [Test]
    public void AFailedWrite_LeavesTheSinkTakingNoCalls()
    {
        var store = new FakeAuditStore { Fails = true };
        var sink = new ChainedAuditSink(store);

        AuditUnavailableException? failed = Assert.CatchAsync<AuditUnavailableException>(() =>
            sink.WriteAsync(Started, CancellationToken.None));
        store.Fails = false;
        AuditUnavailableException? refused = Assert.Catch<AuditUnavailableException>(sink.EnsureReady);
        Assert.CatchAsync<AuditUnavailableException>(() =>
            sink.WriteAsync(Started, CancellationToken.None));

        Assert.Multiple(() =>
        {
            Assert.That(failed?.Message,
                Does.Contain("at memory could not be written").And.Contain("the store refused"));
            Assert.That(refused?.Message, Does.Contain("takes no calls until its process restarts"));
            Assert.That(store.Appends, Is.EqualTo(1));
        });
    }

    /// <summary>
    /// A record that can't be made into a line is refused before the store is asked, naming the tool, and the sink
    /// still takes the next record, chained on as if the refused one had never been.
    /// </summary>
    [Test]
    public async Task ARecordThatCantBeWritten_IsRefused_AndTheNextIsChainedOn()
    {
        var store = new FakeAuditStore();
        var sink = new ChainedAuditSink(store);

        AuditUnavailableException? refused = Assert.CatchAsync<AuditUnavailableException>(() =>
            sink.WriteAsync(Started with { Operation = null! }, CancellationToken.None));
        await sink.WriteAsync(Started, CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(refused?.Message, Does.Contain("GitPush").And.Contain("can't be written as a line"));
            Assert.That(store.Appends, Is.EqualTo(1));
            Assert.That(store.Lines.Single().Envelope.Sequence, Is.EqualTo(1));
            Assert.That(sink.EnsureReady, Throws.Nothing);
        });
    }

    /// <summary>A write still waiting in the store when another fails makes no line: the sink has stopped.</summary>
    [Test]
    public void AWriteWaitingInTheStore_MakesNoLineOnceTheSinkHasStopped()
    {
        var store = new FakeAuditStore { HoldsNext = true };
        var sink = new ChainedAuditSink(store);

        _ = sink.WriteAsync(Started, CancellationToken.None);
        store.Fails = true;
        Assert.CatchAsync<AuditUnavailableException>(() =>
            sink.WriteAsync(Started, CancellationToken.None));

        Assert.That(() => store.Held!(ChainTip.Start), Throws.InstanceOf<AuditUnavailableException>());
    }

    /// <summary>A write cancelled before anything was written leaves the sink taking calls.</summary>
    [Test]
    public void ACancelledWrite_LeavesTheSinkReady()
    {
        var sink = new ChainedAuditSink(new FakeAuditStore());
        using var cancel = new CancellationTokenSource();
        cancel.Cancel();

        Assert.CatchAsync<OperationCanceledException>(() =>
            sink.WriteAsync(Started, cancel.Token));

        Assert.That(sink.EnsureReady, Throws.Nothing);
    }

    /// <summary>
    /// The writer's claim and each start the opening ends are chained after the store's end, and name the store's
    /// writer.
    /// </summary>
    [Test]
    public async Task ARecoveredEnd_IsChained_AndNamesTheStoresWriter()
    {
        var end = new ChainTip(5, ChainHash.Of("an earlier line"u8));
        var store = new FakeAuditStore { End = end };
        store.GoneStarts.Add(Started with { Writer = "gone" });

        int ended = await new ChainedAuditSink(store).OpenAsync(CancellationToken.None);

        AuditEvent[] records =
        [
            .. store.Lines.Select(line => JsonSerializer.Deserialize<AuditEvent>(line.RecordBytes,
                AuditJson.Options)!)
        ];
        Assert.Multiple(() =>
        {
            Assert.That(ended, Is.EqualTo(1));
            Assert.That((store.Lines[0].Envelope.Sequence, store.Lines[0].Envelope.Previous),
                Is.EqualTo((6, end.Hash)));
            Assert.That(store.Lines[1].Envelope.Previous, Is.EqualTo(store.Lines[0].Tip.Hash));
            Assert.That(records[0], Is.TypeOf<AuditEvent.WriterClaim>().With.Property("Writer").EqualTo(store.Writer));
            Assert.That(records[1], Is.EqualTo(Started.UnknownEnd(Started.At) with { Writer = store.Writer }));
        });
    }

    /// <summary>A failed recovery stops the sink as a failed write does: part of a line may be there.</summary>
    [Test]
    public void AFailedRecovery_LeavesTheSinkTakingNoCalls()
    {
        var store = new FakeAuditStore { Fails = true };
        var sink = new ChainedAuditSink(store);

        Assert.CatchAsync<AuditUnavailableException>(() => sink.OpenAsync(CancellationToken.None));
        store.Fails = false;

        Assert.That(sink.EnsureReady, Throws.InstanceOf<AuditUnavailableException>());
    }

    /// <summary>The sink's guarantee is the store's, never more.</summary>
    [Test]
    public void TheGuarantee_IsTheStores()
    {
        var store = new FakeAuditStore();

        Assert.That(new ChainedAuditSink(store).Guarantee, Is.EqualTo(store.Guarantee));
    }

    /// <summary>
    /// Once the sink has written, a store whose end has gone back, as a record moved aside and a fresh folder in its
    /// place leave it, is refused: nothing is written, the refusal names the store and the line it had reached, and
    /// the sink takes no more calls.
    /// </summary>
    [Test]
    public async Task AStoreWhoseEndWentBack_IsRefused_AndTheSinkStops()
    {
        var store = new FakeAuditStore();
        var sink = new ChainedAuditSink(store);
        await sink.WriteAsync(Started, CancellationToken.None);
        store.End = ChainTip.Start;

        AuditUnavailableException? refused = Assert.CatchAsync<AuditUnavailableException>(() =>
            sink.WriteAsync(Started, CancellationToken.None));

        Assert.Multiple(() =>
        {
            Assert.That(refused?.Message, Does.Contain(store.Where).And.Contain("line 1"));
            Assert.That(store.Lines, Has.Count.EqualTo(1));
            Assert.That(sink.EnsureReady, Throws.InstanceOf<AuditUnavailableException>());
        });
    }

    /// <summary>A store whose end moved on past another writer's lines takes the next record after them.</summary>
    [Test]
    public async Task AStoreWhoseEndMovedOn_TakesTheNextRecord()
    {
        var store = new FakeAuditStore();
        var sink = new ChainedAuditSink(store);
        await sink.WriteAsync(Started, CancellationToken.None);
        store.End = new ChainTip(9, ChainHash.Of("another writer's line"u8));

        await sink.WriteAsync(Started, CancellationToken.None);

        Assert.That(store.Lines.Last().Envelope.Sequence, Is.EqualTo(10));
    }
}
