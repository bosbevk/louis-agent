using LouisAgent.Core.Audit.Integrity;
using LouisAgent.Core.Audit.Integrity.Reading;
using LouisAgent.Core.Audit.Records;
using LouisAgent.Core.Audit.Records.Attribution;
using LouisAgent.Core.Audit.Sinks;
using NUnit.Framework;

namespace LouisAgent.Testing.Audit;

/// <summary>
/// What every audit store promises as it appends and opens, whatever it keeps its lines in: a line goes after the
/// store's own end and names the store's writer, two stores of one place in one process keep one chain between them,
/// a cancelled wait for the store's turn writes nothing, and an open states the claim once and ends a gone writer's
/// start as unknown, once, leaving a live one's, and writes nothing when whether a writer lives can't be told.
/// </summary>
/// <remarks>
/// Abstract Test Case, on NUnit's abstract fixture, as <see cref="HostAuditContract"/> is: each store's tests derive it
/// once per place it can keep lines in, and supply a new store on the test's one place, the lines that place holds, a
/// way to hold the place's turn, and its own way to make another writer gone, keep it alive, or leave whether it lives
/// untold. A fresh fixture runs each test.
/// </remarks>
/// <seealso href="https://blog.thecodewhisperer.com/permalink/abstract-test-cases-20-years-later">J. B. Rainsberger: abstract test cases</seealso>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0144-auditable-tool-execution.md">ADR 0144: auditable tool execution</seealso>
[TestFixture]
[FixtureLifeCycle(LifeCycle.InstancePerTestCase)]
public abstract class AuditStoreContract
{
    /// <summary>How many appends two stores of one place share in the test of one chain.</summary>
    private const int ManyAppends = 200;

    /// <summary>Another writer of the place, whose process is gone.</summary>
    private const string Gone = "gone-writer";

    /// <summary>Another writer of the place, whose process is running.</summary>
    private const string Alive = "alive-writer";

    /// <summary>Another writer of the place, whether it lives can't be told.</summary>
    private const string Untold = "untold-writer";

    /// <summary>When every record of the contract says its call ended.</summary>
    private static readonly DateTimeOffset At = new(2026, 12, 14, 12, 0, 0, TimeSpan.Zero);

    /// <summary>A new store on the test's one place, made as a host makes it.</summary>
    protected abstract IAuditStore OpenStore();

    /// <summary>Every line the test's place holds, in the store's own order, each as its exact bytes.</summary>
    protected abstract Task<IReadOnlyList<byte[]>> ReadLinesAsync();

    /// <summary>
    /// Takes the place's turn in this process, as a writer of it holds it, until what it gives is disposed.
    /// </summary>
    protected abstract Task<IDisposable> TakeTheTurnAsync();

    /// <summary>Makes another writer of the place gone, as its process would be once it died.</summary>
    protected abstract Task MakeGoneAsync(string writer);

    /// <summary>Keeps another writer of the place alive, as its running process would.</summary>
    protected abstract Task KeepAliveAsync(string writer);

    /// <summary>Leaves whether another writer of the place lives untold, as a store can't always look.</summary>
    protected abstract Task MakeUntellableAsync(string writer);

    /// <summary>
    /// A line goes after the end the store reads, not one a sink remembers, and names the writer of the store that
    /// wrote it.
    /// </summary>
    [Test]
    public async Task ALine_GoesAfterTheStoresEnd_NamingItsWriter()
    {
        IAuditStore first = OpenStore();
        await new ChainedAuditSink(first).WriteAsync(Record("op-1"), CancellationToken.None);
        IAuditStore second = OpenStore();

        await new ChainedAuditSink(second).WriteAsync(Record("op-2"), CancellationToken.None);

        List<AuditLine> lines = await ReadAsync();
        Assert.That(lines, Has.Count.EqualTo(2));
        Assert.Multiple(() =>
        {
            Assert.That(lines.Select(line => line.Envelope.Sequence), Is.EqualTo(new long[] { 1, 2 }));
            Assert.That(lines[1].Envelope.Previous, Is.EqualTo(lines[0].Envelope.Hash));
            Assert.That(lines.Select(WriterOf), Is.EqualTo(new[] { first.Writer, second.Writer }));
        });
    }

    /// <summary>
    /// Two stores of one place, appending at once through their sinks, leave one chain: each line one more than the
    /// last, naming the last one's hash, and no place held twice.
    /// </summary>
    [Test]
    public async Task TwoStoresOfOnePlace_InterleavingManyAppends_LeaveOneChain()
    {
        ChainedAuditSink[] sinks = [new(OpenStore()), new(OpenStore())];

        await Task.WhenAll(Enumerable.Range(0, ManyAppends).Select(number =>
            sinks[number % 2].WriteAsync(Record($"op-{number}"), CancellationToken.None)));

        List<AuditLine> lines = await ReadAsync();
        Assert.That(lines, Has.Count.EqualTo(ManyAppends));
        Assert.That(lines.Select(line => line.Envelope.Sequence), Is.Unique);
        ChainTip end = ChainTip.Start;
        foreach (AuditLine line in lines)
        {
            Assert.That(line.Envelope.Sequence, Is.EqualTo(end.NextSequence));
            Assert.That(line.Envelope.Previous, Is.EqualTo(end.Hash), $"line {end.NextSequence}");
            end = line.Tip;
        }
    }

    /// <summary>
    /// A write still waiting for the place's turn can be cancelled; it writes nothing, and the sink takes calls after.
    /// </summary>
    [Test]
    public async Task ACancelledWaitForTheTurn_WritesNothing_AndTheSinkStaysReady()
    {
        var sink = new ChainedAuditSink(OpenStore());
        IDisposable held = await TakeTheTurnAsync();
        using var cancel = new CancellationTokenSource();

        Task waiting = sink.WriteAsync(Record("op-1"), cancel.Token);
        await cancel.CancelAsync();
        Assert.CatchAsync<OperationCanceledException>(() => waiting);
        held.Dispose();

        IReadOnlyList<byte[]> lines = await ReadLinesAsync();
        Assert.Multiple(() =>
        {
            Assert.That(lines, Is.Empty);
            Assert.That(sink.EnsureReady, Throws.Nothing);
        });
    }

    /// <summary>Two stores of one place, each opened, state their writer's claim once between them.</summary>
    [Test]
    public async Task OpeningTwoStoresOfOnePlace_StatesTheClaimOnce()
    {
        IAuditStore store = OpenStore();

        await new ChainedAuditSink(store).OpenAsync(CancellationToken.None);
        await new ChainedAuditSink(OpenStore()).OpenAsync(CancellationToken.None);

        List<AuditEvent> records = await RecordsAsync();
        Assert.That(records.Select(record => (record is AuditEvent.WriterClaim, record.Writer)),
            Is.EqualTo(new[] { (true, store.Writer) }));
    }

    /// <summary>A gone writer's start is ended as unknown after the claim, by the writer that opened.</summary>
    [Test]
    public async Task AGoneWritersStart_IsEndedUnknown_AfterTheClaim()
    {
        await PlaceAsync(Gone, Start("op-1"));
        await MakeGoneAsync(Gone);
        IAuditStore store = OpenStore();

        int ended = await new ChainedAuditSink(store).OpenAsync(CancellationToken.None);

        List<AuditEvent> records = await RecordsAsync();
        Assert.Multiple(() =>
        {
            Assert.That(ended, Is.EqualTo(1));
            Assert.That(records.Select(Summary), Is.EqualTo(new (string, string, AuditStage?, AuditOutcome?)[]
            {
                (Gone, "op-1", AuditStage.Started, null),
                (store.Writer, "claim", null, null),
                (store.Writer, "op-1", AuditStage.Ended, AuditOutcome.Unknown),
            }));
        });
    }

    /// <summary>A live writer's start is left open: its call may be running now.</summary>
    [Test]
    public async Task ALiveWritersStart_IsLeftOpen()
    {
        await PlaceAsync(Alive, Start("op-1"));
        await KeepAliveAsync(Alive);

        int ended = await new ChainedAuditSink(OpenStore()).OpenAsync(CancellationToken.None);

        List<AuditEvent> records = await RecordsAsync();
        Assert.That((ended, records.Count), Is.EqualTo((0, 2)));
    }

    /// <summary>A second open, after the first ended a gone writer's start, ends nothing twice.</summary>
    [Test]
    public async Task ASecondOpen_EndsNothingTwice()
    {
        await PlaceAsync(Gone, Start("op-1"));
        await MakeGoneAsync(Gone);

        int first = await new ChainedAuditSink(OpenStore()).OpenAsync(CancellationToken.None);
        int second = await new ChainedAuditSink(OpenStore()).OpenAsync(CancellationToken.None);

        List<AuditEvent> records = await RecordsAsync();
        Assert.That((first, second, records.Count), Is.EqualTo((1, 0, 3)));
    }

    /// <summary>
    /// A start whose writer can't be told alive or gone stops the open, naming that writer, with nothing written.
    /// </summary>
    [Test]
    public async Task AWriterThatCantBeTold_StopsTheOpen_WritingNothing()
    {
        await PlaceAsync(Untold, Start("op-1"));
        await MakeUntellableAsync(Untold);
        var sink = new ChainedAuditSink(OpenStore());

        var stopped = Assert.CatchAsync<AuditUnavailableException>(() => sink.OpenAsync(CancellationToken.None));

        IReadOnlyList<byte[]> lines = await ReadLinesAsync();
        Assert.Multiple(() =>
        {
            Assert.That(stopped?.Message, Does.Contain(Untold));
            Assert.That(lines, Has.Count.EqualTo(1));
        });
    }

    /// <summary>
    /// A line naming another writer, appended at the place's end through a store of it, as that writer would have.
    /// </summary>
    private Task PlaceAsync(string writer, AuditEvent record) =>
        AnotherWritersStore.PlaceAsync(OpenStore(), writer, record);

    /// <summary>Every line's record, in order; a line or a record that doesn't read fails the test.</summary>
    private async Task<List<AuditEvent>> RecordsAsync() => [.. (await ReadAsync()).Select(RecordOf)];

    /// <summary>A record as its writer, its operation or "claim", and a call's stage and outcome.</summary>
    private static (string, string, AuditStage?, AuditOutcome?) Summary(AuditEvent record) => record switch
    {
        AuditEvent.ToolCall call => (call.Writer, call.Operation, call.Stage, call.Outcome),
        _ => (record.Writer, "claim", null, null),
    };

    /// <summary>Every line the place holds, each read strictly; a line that doesn't read fails the test.</summary>
    private async Task<List<AuditLine>> ReadAsync()
    {
        List<AuditLine> lines = [];
        foreach (byte[] bytes in await ReadLinesAsync())
        {
            if (!AuditEnvelope.TryRead(bytes, out AuditLine? line, out EnvelopeProblem? problem))
                Assert.Fail($"line {lines.Count + 1} doesn't read: {problem}");
            lines.Add(line!);
        }

        return lines;
    }

    /// <summary>The writer a line's record names; a record that doesn't read fails the test.</summary>
    private static string WriterOf(AuditLine line) => RecordOf(line).Writer;

    /// <summary>A line's record; one that doesn't read fails the test.</summary>
    private static AuditEvent RecordOf(AuditLine line)
    {
        if (!AuditEventReader.TryRead(line.RecordBytes, out AuditEvent? record, out string? reason))
            Assert.Fail($"line {line.Envelope.Sequence}'s record doesn't read: {reason}");
        return record!;
    }

    /// <summary>An effect's start, the same for every operation but its id.</summary>
    private static AuditEvent.ToolCall Start(string operation) => Record(operation) with
    {
        Stage = AuditStage.Started,
        Outcome = null
    };

    /// <summary>A call's end, the same for every operation but its id.</summary>
    private static AuditEvent.ToolCall Record(string operation) => new(operation, "call-1", "WriteFile",
        new AuditEffect(ReadOnly: false, Destructive: true, Idempotent: false, OpenWorld: false,
            Source: EffectSource.Declared), [], "5f1a0c3b9d2e4a68", AuditStage.Ended,
        AuditOutcome.Ran, "s-1", 1, "cli", AuditAttribution.Ungated, At);
}
