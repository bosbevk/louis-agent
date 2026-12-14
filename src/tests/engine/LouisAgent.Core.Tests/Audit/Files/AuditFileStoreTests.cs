using System.Text.Json;
using LouisAgent.Core.Audit.Files;
using LouisAgent.Core.Audit.Files.Segments;
using LouisAgent.Core.Audit.Integrity;
using LouisAgent.Core.Audit.Integrity.Reading;
using LouisAgent.Core.Audit.Platform;
using LouisAgent.Core.Audit.Records;
using LouisAgent.Core.Audit.Records.Attribution;
using LouisAgent.Core.Audit.Sinks;
using LouisAgent.Core.Config.Choices;
using LouisAgent.Core.Config.Limits;
using Microsoft.Extensions.Time.Testing;

namespace LouisAgent.Core.Tests.Audit.Files;

/// <summary>
/// The default store, a folder of monthly files: a flushed line is on the disk when its write returns, the chain runs
/// on across months, a new name is synced after its line is written, a torn last line is kept and named by the next
/// segment's first line, and many writers keep one chain.
/// </summary>
public class AuditFileStoreTests
{
    private const string November = "audit-2026-11.jsonl";
    private static readonly DateTimeOffset LastMinuteOfNovember = new(2026, 11, 30, 23, 59, 0, TimeSpan.Zero);

    /// <summary>The host's limits at their defaults, the wait for a lock among them.</summary>
    private static readonly HostLimits Limits = new();

    /// <summary>Format-3's frozen folder of lines, as a store of that format wrote them.</summary>
    private static readonly string FormatThreeFixture = Path.Combine(TestPaths.RepoRoot, "src", "tests", "engine",
        "LouisAgent.Core.Tests", "Audit", "Records", "format-3.fixture");

    private string _logs = "";
    private string _folder = "";
    private FakeTimeProvider _clock = null!;
    private RecordingFolderSync _syncs = null!;

    /// <summary>The format's folder inside the audit folder, where the store keeps its files.</summary>
    private string Format => AuditFormat.FolderIn(_folder);

    /// <summary>A logs folder of its own, an audit folder not yet in it, and a clock at November's end.</summary>
    [SetUp]
    public void MakeTheLogsFolder()
    {
        _logs = Directory.CreateTempSubdirectory("audit-store-").FullName;
        _folder = Path.Combine(_logs, "audit");
        _clock = new FakeTimeProvider(LastMinuteOfNovember);
        _syncs = new RecordingFolderSync();
    }

    /// <summary>Takes the logs folder away again.</summary>
    [TearDown]
    public void RemoveTheLogsFolder() => Directory.Delete(_logs, recursive: true);

    /// <summary>A flushed write's line is in the file, whole and first in the chain, when the write returns.</summary>
    [Test]
    public async Task AFlushedWrite_IsReadBackWhenItReturns()
    {
        ChainedAuditSink sink = Sink();

        await sink.WriteAsync(Record("op-1"), CancellationToken.None);

        List<AuditLine> lines = Lines(November);
        Assert.Multiple(() =>
        {
            Assert.That(lines, Has.Count.EqualTo(1));
            Assert.That(lines[0].Envelope.Sequence, Is.EqualTo(1));
            Assert.That(lines[0].Envelope.Previous, Is.EqualTo(ChainTip.Start.Hash));
            Assert.That(JsonSerializer.Deserialize<AuditEvent>(lines[0].RecordBytes, AuditJson.Options),
                Is.EqualTo(Record("op-1") with { Writer = Store().Writer }));
        });
    }

    /// <summary>A new month's first line names the month before's last hash, and its sequence carries on.</summary>
    [Test]
    public async Task TheChain_CarriesOnIntoTheNextMonth()
    {
        ChainedAuditSink sink = Sink();

        await sink.WriteAsync(Record("op-1"), CancellationToken.None);
        _clock.Advance(TimeSpan.FromMinutes(2));
        await sink.WriteAsync(Record("op-2"), CancellationToken.None);

        AuditLine november = Lines(November).Single();
        AuditLine december = Lines("audit-2026-12.jsonl").Single();
        Assert.Multiple(() =>
        {
            Assert.That(december.Envelope.Previous, Is.EqualTo(november.Envelope.Hash));
            Assert.That(december.Envelope.Sequence, Is.EqualTo(2));
        });
    }

    /// <summary>
    /// A missing folder is made, its format's folder inside it, each new one synced in its parent, outermost first,
    /// and then the format's folder once the writer's lock file is in it, so no line can name a lock file a power
    /// cut could lose. The store is still where it was asked to be.
    /// </summary>
    [Test]
    public void ANewFolder_IsSyncedInItsParent_AndTheWritersLockFileInIt_BeforeTheStoreIsMade()
    {
        string deep = Path.Combine(_logs, "deep");
        _folder = Path.Combine(deep, "audit");

        AuditFileStore store = Store();

        Assert.Multiple(() =>
        {
            Assert.That(_syncs.Syncs.Select(sync => sync.Folder),
                Is.EqualTo((string[])[_logs, deep, _folder, Format]));
            Assert.That(store.Where, Is.EqualTo(_folder));
            Assert.That(Path.Combine(Format, WriterLock.FileName(store.Writer)), Does.Exist);
        });
    }

    /// <summary>
    /// A store opened on a folder whose top holds an earlier format's lines writes only in its format's folder, and
    /// leaves the top as it was.
    /// </summary>
    [Test]
    public async Task AFolderHoldingAnEarlierFormat_IsWrittenOnlyInItsFormatsFolder()
    {
        Directory.CreateDirectory(_folder);
        string earlier = Path.Combine(_folder, November);
        await File.WriteAllTextAsync(earlier, "an earlier format's line\n");

        await Sink().WriteAsync(Record("op-1"), CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(File.ReadAllText(earlier), Is.EqualTo("an earlier format's line\n"));
            Assert.That(Directory.EnumerateFileSystemEntries(_folder).Select(Path.GetFileName).Order(),
                Is.EqualTo((string[])[November, AuditFormat.Folder]));
            Assert.That(AuditSegments.All(Format), Has.Exactly(1).Items);
        });
    }

    /// <summary>
    /// A store opened on a folder holding format-3's lines writes only in format-4's folder, and leaves format-3's
    /// as they were, never to be read again.
    /// </summary>
    [Test]
    public async Task AFolderHoldingFormat3_IsWrittenOnlyInFormat4()
    {
        string formatThree = Directory.CreateDirectory(Path.Combine(_folder, "format-3")).FullName;
        string earlier = Path.Combine(formatThree, "audit-2026-12.jsonl");
        File.Copy(Path.Combine(FormatThreeFixture, "audit-2026-12.jsonl"), earlier);
        byte[] before = await File.ReadAllBytesAsync(earlier);

        await Sink().WriteAsync(Record("op-1"), CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(File.ReadAllBytes(earlier), Is.EqualTo(before));
            Assert.That(Directory.EnumerateFileSystemEntries(formatThree).Select(Path.GetFileName),
                Is.EqualTo((string[])["audit-2026-12.jsonl"]));
            Assert.That(Directory.EnumerateDirectories(_folder).Select(Path.GetFileName).Order(),
                Is.EqualTo((string[])["format-3", "format-4"]));
            Assert.That(AuditSegments.All(Path.Combine(_folder, "format-4")), Has.Exactly(1).Items);
        });
    }

    /// <summary>A file store's claim says its store is a file, naming no database.</summary>
    [Test]
    public async Task AFileStoresClaim_SaysItsStoreIsAFile()
    {
        await Sink().OpenAsync(CancellationToken.None);

        var claim = JsonSerializer.Deserialize<AuditEvent>(Lines(November)[0].RecordBytes, AuditJson.Options);
        Assert.That(claim, Is.InstanceOf<AuditEvent.WriterClaim>().With.Property(nameof(AuditEvent.WriterClaim.Store))
            .EqualTo(AuditStoreKind.File));
    }

    /// <summary>Every line names the folder's writer in this process, whichever store of it wrote the line.</summary>
    [Test]
    public async Task EveryLine_NamesTheFoldersWriter()
    {
        await Sink().WriteAsync(Record("op-1"), CancellationToken.None);
        await Sink().WriteAsync(Record("op-2"), CancellationToken.None);

        IEnumerable<string?> writers = Lines(November).Select(line =>
            JsonSerializer.Deserialize<AuditEvent>(line.RecordBytes, AuditJson.Options)?.Writer);
        Assert.That(writers, Is.EqualTo((string[])[Store().Writer, Store().Writer]));
    }

    /// <summary>A folder whose new name can't be synced gives no store at all.</summary>
    [Test]
    public void AFolderThatCannotBeSynced_GivesNoStore()
    {
        _syncs.Fails = true;

        Assert.That(Store, Throws.InstanceOf<IOException>());
    }

    /// <summary>A month's new file is synced in its folder after its first line, and never again after.</summary>
    [Test]
    public async Task ANewMonthsFile_IsSyncedAfterItsFirstLine_AndOnlyThen()
    {
        ChainedAuditSink sink = Sink();
        _syncs.Syncs.Clear();

        await sink.WriteAsync(Record("op-1"), CancellationToken.None);
        await sink.WriteAsync(Record("op-2"), CancellationToken.None);

        Assert.That(_syncs.Syncs, Is.EqualTo((List<(string, int)>)[(Format, 1)]));
    }

    /// <summary>A write that fails leaves the sink refusing every call, and nothing more is written.</summary>
    [Test]
    public void AFailedWrite_LeavesTheSinkTakingNoCalls()
    {
        ChainedAuditSink sink = Sink();
        _syncs.Fails = true;

        AuditUnavailableException? failed = Assert.CatchAsync<AuditUnavailableException>(() =>
            sink.WriteAsync(Record("op-1"), CancellationToken.None));
        _syncs.Fails = false;
        AuditUnavailableException? refused = Assert.Catch<AuditUnavailableException>(sink.EnsureReady);
        Assert.CatchAsync<AuditUnavailableException>(() =>
            sink.WriteAsync(Record("op-2"), CancellationToken.None));

        Assert.Multiple(() =>
        {
            Assert.That(failed?.Message, Does.Contain("could not be written").And.Contain("the disk refused the sync"));
            Assert.That(refused?.Message, Does.Contain("takes no calls until its process restarts"));
            Assert.That(Lines(November), Has.Count.EqualTo(1));
        });
    }

    /// <summary>
    /// A torn last line is kept as it is, and the next line opens the month's next segment, naming the torn bytes
    /// and carrying the chain on from the last whole line, the new name synced once its line is in it.
    /// </summary>
    [Test]
    public async Task ATornLastLine_IsKept_AndTheNextLineOpensTheNextSegmentNamingIt()
    {
        ChainedAuditSink sink = Sink();
        await sink.WriteAsync(Record("op-1"), CancellationToken.None);
        ChainTip whole = Lines(November).Single().Tip;
        byte[] kept = Torn(November, """{"v":1,"se"""u8);

        await sink.WriteAsync(Record("op-2"), CancellationToken.None);

        AuditLine next = Lines("audit-2026-11.2.jsonl").Single();
        Assert.Multiple(() =>
        {
            Assert.That(File.ReadAllBytes(Path.Combine(Format, November)), Is.EqualTo(kept));
            Assert.That(next.Envelope.Previous, Is.EqualTo(whole.Hash));
            Assert.That(next.Envelope.Sequence, Is.EqualTo(whole.NextSequence));
            Assert.That(next.Envelope.Torn,
                Is.EqualTo((TornBytes[])[TornBytes.Of(November, kept.Length - 10, kept.AsSpan(^10))]));
            Assert.That(_syncs.Syncs.Last().Folder, Is.EqualTo(Format));
        });
    }

    /// <summary>A segment cut off before its first line is a tear too, so the next names both, oldest first.</summary>
    [Test]
    public async Task ASegmentCutOffBeforeItsFirstLine_IsNamedTooByTheNext()
    {
        ChainedAuditSink sink = Sink();
        await sink.WriteAsync(Record("op-1"), CancellationToken.None);
        byte[] kept = Torn(November, """{"v":1"""u8);
        await File.WriteAllBytesAsync(Path.Combine(Format, "audit-2026-11.2.jsonl"), []);

        await sink.WriteAsync(Record("op-2"), CancellationToken.None);

        TornBytes[] named =
            [TornBytes.Of(November, kept.Length - 6, kept.AsSpan(^6)), TornBytes.Of("audit-2026-11.2.jsonl", 0, [])];
        Assert.That(Lines("audit-2026-11.3.jsonl").Single().Envelope.Torn, Is.EqualTo(named));
    }

    /// <summary>A tear found after its month has passed goes on in the month the next write goes to.</summary>
    [Test]
    public async Task ATearFoundAfterItsMonth_GoesOnInTheNextWritesMonth()
    {
        ChainedAuditSink sink = Sink();
        await sink.WriteAsync(Record("op-1"), CancellationToken.None);
        byte[] kept = Torn(November, """{"v":1"""u8);
        _clock.Advance(TimeSpan.FromMinutes(2));

        await sink.WriteAsync(Record("op-2"), CancellationToken.None);

        Assert.That(Lines("audit-2026-12.jsonl").Single().Envelope.Torn,
            Is.EqualTo((TornBytes[])[TornBytes.Of(November, kept.Length - 6, kept.AsSpan(^6))]));
    }

    /// <summary>
    /// A whole last line that doesn't read isn't torn but changed, so nothing goes after it and the sink stops.
    /// </summary>
    [Test]
    public async Task AWholeLastLineThatDoesntRead_IsNeverWrittenAfter()
    {
        ChainedAuditSink sink = Sink();
        await sink.WriteAsync(Record("op-1"), CancellationToken.None);
        byte[] kept = Torn(November, "not a line\n"u8);

        AuditUnavailableException? failed = Assert.CatchAsync<AuditUnavailableException>(() =>
            sink.WriteAsync(Record("op-2"), CancellationToken.None));

        Assert.Multiple(() =>
        {
            Assert.That(failed?.Message, Does.Contain("isn't a whole audit line"));
            Assert.That(File.ReadAllBytes(Path.Combine(Format, November)), Is.EqualTo(kept));
            Assert.That(AuditSegments.All(Format), Has.Exactly(1).Items);
            Assert.That(sink.EnsureReady, Throws.InstanceOf<AuditUnavailableException>());
        });
    }

    /// <summary>A line another sink wrote is read before the next, so each carries the file's own chain on.</summary>
    [Test]
    public async Task AnotherSinksLine_IsReadBeforeTheNext()
    {
        ChainedAuditSink first = Sink();
        ChainedAuditSink second = Sink();

        await first.WriteAsync(Record("op-1"), CancellationToken.None);
        await second.WriteAsync(Record("op-2"), CancellationToken.None);
        await first.WriteAsync(Record("op-3"), CancellationToken.None);

        AssertOneChain(Lines(November), 3);
    }

    /// <summary>Many writes at once through two sinks on one folder leave one chain, with no sequence twice.</summary>
    [Test]
    public async Task ManyWritesAtOnce_ThroughTwoSinks_LeaveOneChain()
    {
        ChainedAuditSink[] sinks = [Sink(), Sink()];

        IEnumerable<Task> writes = Enumerable.Range(0, 80).Select(number =>
            sinks[number % 2].WriteAsync(Record($"op-{number}"), CancellationToken.None));
        await Task.WhenAll(writes);

        AssertOneChain(Lines(November), 80);
    }

    /// <summary>A write still waiting for the folder's gate can be cancelled, and the sink is ready after it.</summary>
    [Test]
    public async Task AWriteWaitingForTheGate_CanBeCancelled_AndTheSinkStaysReady()
    {
        ChainedAuditSink sink = Sink();
        IDisposable held = await AuditGate.For(Format).EnterAsync(CancellationToken.None);
        using var cancel = new CancellationTokenSource();

        Task waiting = sink.WriteAsync(Record("op-1"), cancel.Token);
        await cancel.CancelAsync();
        Assert.CatchAsync<OperationCanceledException>(() => waiting);
        held.Dispose();

        Assert.That(sink.EnsureReady, Throws.Nothing);
    }

    /// <summary>
    /// A write whose append lock another process holds past the limit is refused, naming the lock, and never hangs;
    /// the sink still takes calls once the lock is let go.
    /// </summary>
    [Test]
    public async Task AnAppendLockHeldPastTheLimit_RefusesTheWrite_AndTheSinkStaysReady()
    {
        var locks = new HeldLocks();
        locks.HeldElsewhere.Add("append.lock");
        var sink = new ChainedAuditSink(AuditFileStore.Create(_folder, locks, _syncs, _clock, Limits));

        Task waiting = sink.WriteAsync(Record("op-1"), CancellationToken.None);
        _clock.Advance(Limits.AuditLockTimeout);
        Task ended = await Task.WhenAny(waiting, Task.Delay(TimeSpan.FromSeconds(5)));

        AuditUnavailableException? refused = Assert.CatchAsync<AuditUnavailableException>(() => ended);
        locks.HeldElsewhere.Clear();
        Assert.Multiple(() =>
        {
            Assert.That(refused?.Message, Does.Contain(Path.Combine(Format, "append.lock")));
            Assert.That(sink.EnsureReady, Throws.Nothing);
        });
    }

    /// <summary>The store says what a flushed write gives in its own folder, never more.</summary>
    [Test]
    public void TheGuarantee_IsItsFolders() =>
        Assert.That(Store().Guarantee,
            Is.EqualTo(AuditGuarantee.For(OperatingSystem.IsLinux(), AuditGuarantee.FileSystemOf(Format))));

    /// <summary>The store on the test's folder, with the OS's own lock and the recording folder sync.</summary>
    private AuditFileStore Store() => AuditFileStore.Create(_folder, new OsFileLock(), _syncs, _clock, Limits);

    /// <summary>The audit record over a store on the test's folder.</summary>
    private ChainedAuditSink Sink() => new(Store());

    /// <summary>A call's end, the same for every number but its operation.</summary>
    private static AuditEvent.ToolCall Record(string operation) => new(operation, "call-1", "WriteFile",
        new AuditEffect(ReadOnly: false, Destructive: true, Idempotent: false, OpenWorld: false,
            Source: EffectSource.Declared), [], "5f1a0c3b9d2e4a68", AuditStage.Ended,
        AuditOutcome.Ran, "s-1", 1, "cli", AuditAttribution.Ungated, LastMinuteOfNovember);

    /// <summary>Bytes added to a month's file as a cut-off write leaves them, and all the file then holds.</summary>
    private byte[] Torn(string fileName, ReadOnlySpan<byte> bytes)
    {
        string file = Path.Combine(Format, fileName);
        File.AppendAllBytes(file, bytes.ToArray());
        return File.ReadAllBytes(file);
    }

    /// <summary>Every line of a month's file, each read strictly; a line that doesn't read fails the test.</summary>
    private List<AuditLine> Lines(string fileName)
    {
        byte[] bytes = File.ReadAllBytes(Path.Combine(Format, fileName));
        Assert.That(bytes.Length == 0 || bytes[^1] == '\n', Is.True, $"{fileName} doesn't end in a whole line");

        List<AuditLine> lines = [];
        int start = 0;
        for (int end = Array.IndexOf(bytes, (byte)'\n'); end >= 0; end = Array.IndexOf(bytes, (byte)'\n', start))
        {
            if (!AuditEnvelope.TryRead(bytes.AsSpan(start..end), out AuditLine? line, out EnvelopeProblem? problem))
                Assert.Fail($"line {lines.Count + 1} of {fileName} doesn't read: {problem}");
            lines.Add(line!);
            start = end + 1;
        }

        return lines;
    }

    /// <summary>The lines are one chain: sequence 1 upward, each naming the hash of the one before.</summary>
    private static void AssertOneChain(List<AuditLine> lines, int count)
    {
        Assert.That(lines, Has.Count.EqualTo(count));
        ChainTip tip = ChainTip.Start;
        foreach (AuditLine line in lines)
        {
            Assert.That(line.Envelope.Previous, Is.EqualTo(tip.Hash), $"line {tip.NextSequence}");
            Assert.That(line.Envelope.Sequence, Is.EqualTo(tip.NextSequence));
            tip = line.Tip;
        }
    }
}
