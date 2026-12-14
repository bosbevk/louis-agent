using LouisAgent.Core.Audit.Integrity;
using LouisAgent.Core.Audit.Integrity.Reading;
using LouisAgent.Core.Audit.Records;
using LouisAgent.Core.Audit.Records.Attribution;
using LouisAgent.Core.Audit.Sinks;
using NUnit.Framework;

namespace LouisAgent.Testing.Audit;

/// <summary>
/// What every audit store promises as it appends, whatever it keeps its lines in: a line goes after the store's own
/// end and names the store's writer, two stores of one place in one process keep one chain between them, and a
/// cancelled wait for the store's turn writes nothing.
/// </summary>
/// <remarks>
/// Abstract Test Case, on NUnit's abstract fixture, as <see cref="HostAuditContract"/> is: each store's tests derive it
/// once per place it can keep lines in, and supply a new store on the test's one place, the lines that place holds, and
/// a way to hold the place's turn. A fresh fixture runs each test.
/// </remarks>
/// <seealso href="https://blog.thecodewhisperer.com/permalink/abstract-test-cases-20-years-later">J. B. Rainsberger: abstract test cases</seealso>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0144-auditable-tool-execution.md">ADR 0144: auditable tool execution</seealso>
[TestFixture]
[FixtureLifeCycle(LifeCycle.InstancePerTestCase)]
public abstract class AuditStoreContract
{
    /// <summary>How many appends two stores of one place share in the test of one chain.</summary>
    private const int ManyAppends = 200;

    /// <summary>When every record of the contract says its call ended.</summary>
    private static readonly DateTimeOffset At = new(2026, 12, 14, 12, 0, 0, TimeSpan.Zero);

    /// <summary>A new store on the test's one place, opened as a host opens it.</summary>
    protected abstract IAuditStore OpenStore();

    /// <summary>Every line the test's place holds, in the store's own order, each as its exact bytes.</summary>
    protected abstract Task<IReadOnlyList<byte[]>> ReadLinesAsync();

    /// <summary>
    /// Takes the place's turn in this process, as a writer of it holds it, until what it gives is disposed.
    /// </summary>
    protected abstract Task<IDisposable> TakeTheTurnAsync();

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
    private static string WriterOf(AuditLine line)
    {
        if (!AuditEventReader.TryRead(line.RecordBytes, out AuditEvent? record, out string? reason))
            Assert.Fail($"line {line.Envelope.Sequence}'s record doesn't read: {reason}");
        return record!.Writer;
    }

    /// <summary>A call's end, the same for every operation but its id.</summary>
    private static AuditEvent.ToolCall Record(string operation) => new(operation, "call-1", "WriteFile",
        new AuditEffect(ReadOnly: false, Destructive: true, Idempotent: false, OpenWorld: false,
            Source: EffectSource.Declared), [], "5f1a0c3b9d2e4a68", AuditStage.Ended,
        AuditOutcome.Ran, "s-1", 1, "cli", AuditAttribution.Ungated, At);
}
