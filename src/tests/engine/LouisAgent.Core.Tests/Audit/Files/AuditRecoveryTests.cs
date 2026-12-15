using System.Text;
using System.Text.Json;
using LouisAgent.Core.Audit.Files;
using LouisAgent.Core.Audit.Files.Segments;
using LouisAgent.Core.Audit.Integrity;
using LouisAgent.Core.Audit.Platform;
using LouisAgent.Core.Audit.Records;
using LouisAgent.Core.Audit.Records.Attribution;
using LouisAgent.Core.Audit.Records.Decisions;
using LouisAgent.Core.Audit.Sinks;
using LouisAgent.Core.Config.Choices;
using LouisAgent.Core.Config.Limits;
using Microsoft.Extensions.Time.Testing;

namespace LouisAgent.Core.Tests.Audit.Files;

/// <summary>
/// Recovery at start: an effect's start with no end, written by a writer whose process is gone, is ended as unknown,
/// once. A live writer's starts and this writer's own are left, and a writer recovery can't look at makes it fail.
/// </summary>
public class AuditRecoveryTests
{
    private const string November = "audit-2026-11.jsonl";
    private static readonly DateTimeOffset Now = new(2026, 11, 30, 12, 0, 0, TimeSpan.Zero);

    private string _folder = "";
    private string _format = "";
    private ChainTip _tip = ChainTip.Start;
    private HeldLocks _locks = null!;

    /// <summary>An audit folder of the test's own and its format's folder, with no line in it yet.</summary>
    [SetUp]
    public void MakeTheFolder()
    {
        _folder = Directory.CreateTempSubdirectory("audit-recovery-").FullName;
        _format = Directory.CreateDirectory(AuditFormat.FolderIn(_folder)).FullName;
        _tip = ChainTip.Start;
        _locks = new HeldLocks();
    }

    /// <summary>Takes the folder away again.</summary>
    [TearDown]
    public void RemoveTheFolder() => Directory.Delete(_folder, recursive: true);

    /// <summary>A gone writer's start is ended as unknown by this writer, and only once.</summary>
    [Test]
    public async Task AGoneWritersStart_IsEndedUnknown_Once()
    {
        LockFileOf("gone");
        WriteAs("gone", November, Start("op-1"));
        ChainedAuditSink sink = Sink();
        Assert.That(Records(November), Has.Count.EqualTo(1), "the start to recover is where the store reads");

        int ended = await sink.OpenAsync(CancellationToken.None);
        int again = await sink.OpenAsync(CancellationToken.None);

        AuditEvent.ToolCall expected = Start("op-1") with
        {
            Stage = AuditStage.Ended,
            Outcome = AuditOutcome.Unknown,
            At = Now,
            Writer = Store().Writer,
        };
        Assert.Multiple(() =>
        {
            Assert.That((ended, again), Is.EqualTo((1, 0)));
            Assert.That(Records(November),
                Is.EqualTo((AuditEvent[])[Start("op-1") with { Writer = "gone" }, expected]));
        });
    }

    /// <summary>A start whose writer still holds its lock is left: that call may be running now.</summary>
    [Test]
    public async Task ALiveWritersStart_IsLeft()
    {
        LockFileOf("live");
        _locks.HeldElsewhere.Add(WriterLock.FileName("live"));
        WriteAs("live", November, Start("op-1"));

        int ended = await Sink().OpenAsync(CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That((ended, Records(November).Count), Is.EqualTo((0, 1)));
            Assert.That(_locks.Probed, Is.EqualTo((string[])[Path.Combine(_format, WriterLock.FileName("live"))]));
        });
    }

    /// <summary>This writer's own start is left, its lock file never opened: on Linux that would let it go.</summary>
    [Test]
    public async Task ItsOwnStart_IsLeft_AndItsLockFileNeverOpened()
    {
        ChainedAuditSink sink = Sink();
        await sink.WriteAsync(Start("op-1"), CancellationToken.None);

        int ended = await sink.OpenAsync(CancellationToken.None);

        Assert.That((ended, _locks.Probed.Count), Is.EqualTo((0, 0)));
    }

    /// <summary>A start that has its end is left, whoever wrote it.</summary>
    [Test]
    public async Task AStartWithItsEnd_IsLeft()
    {
        LockFileOf("gone");
        WriteAs("gone", November, Start("op-1"));
        WriteAs("gone", November, Start("op-1") with
        {
            Stage = AuditStage.Ended,
            Outcome = AuditOutcome.Ran
        });

        Assert.That(await Sink().OpenAsync(CancellationToken.None), Is.Zero);
    }

    /// <summary>
    /// A decision line between a start and its end is passed by: it opens and closes no call, and the end after it
    /// is still read.
    /// </summary>
    [Test]
    public async Task ADecisionLine_IsPassedBy()
    {
        LockFileOf("gone");
        WriteAs("gone", November, Start("op-1"));
        WriteAs("gone", November, Refusal());
        WriteAs("gone", November, Start("op-1") with
        {
            Stage = AuditStage.Ended,
            Outcome = AuditOutcome.Ran
        });

        Assert.That(await Sink().OpenAsync(CancellationToken.None), Is.Zero);
    }

    /// <summary>A start months back is found and ended: recovery reads every file, not only the newest.</summary>
    [Test]
    public async Task AGoneWritersStartMonthsBack_IsEnded()
    {
        LockFileOf("gone");
        WriteAs("gone", "audit-2026-09.jsonl", Start("op-1"));
        WriteAs("gone", "audit-2026-10.jsonl", Start("op-2"));
        WriteAs("gone", "audit-2026-10.jsonl", Start("op-2") with
        {
            Stage = AuditStage.Ended,
            Outcome = AuditOutcome.Ran
        });

        int ended = await Sink().OpenAsync(CancellationToken.None);

        Assert.That((ended, Records(November).Single().Operation), Is.EqualTo((1, "op-1")));
    }

    /// <summary>
    /// A writer whose lock file isn't there can't be asked whether it lives, so recovery fails, naming the file, and
    /// writes nothing; the sink still takes calls.
    /// </summary>
    [Test]
    public void AWriterWithNoLockFile_FailsRecovery_NamingIt()
    {
        WriteAs("vanished", November, Start("op-1"));
        ChainedAuditSink sink = Sink();

        AuditUnavailableException? failed =
            Assert.CatchAsync<AuditUnavailableException>(() => sink.OpenAsync(CancellationToken.None));

        Assert.Multiple(() =>
        {
            Assert.That(failed?.Message, Does.Contain(WriterLock.FileName("vanished")).And.Contain("op-1"));
            Assert.That(Records(November), Has.Count.EqualTo(1));
            Assert.That(sink.EnsureReady, Throws.Nothing);
        });
    }

    /// <summary>
    /// A whole line whose record this build can't read stops recovery before it writes anything, naming the file, the
    /// line and why, and the sink still takes calls: a guess about that line could end a call still running.
    /// </summary>
    [Test]
    public void ARecordThatDoesntRead_StopsRecovery_AndTheFolderIsUnchanged()
    {
        LockFileOf("gone");
        WriteAs("gone", November, Start("op-1"));
        const int current = AuditEvent.ToolCall.CurrentSchema;
        const int later = current + 1;
        string newer = Encoding.UTF8.GetString(AuditJson.BytesOf(Start("op-2") with { Writer = "gone" }));
        WriteLine(November, Encoding.UTF8.GetBytes(newer.Replace($"\"schema\":{current}", $"\"schema\":{later}")));
        byte[] before = File.ReadAllBytes(Path.Combine(_format, November));
        ChainedAuditSink sink = Sink();

        AuditUnavailableException? stopped =
            Assert.CatchAsync<AuditUnavailableException>(() => sink.OpenAsync(CancellationToken.None));

        Assert.Multiple(() =>
        {
            Assert.That(stopped?.Message,
                Does.Contain(November).And.Contain("line 2").And.Contain($"schema {later}"));
            Assert.That(File.ReadAllBytes(Path.Combine(_format, November)), Is.EqualTo(before));
            Assert.That(sink.EnsureReady, Throws.Nothing);
        });
    }

    /// <summary>Torn bytes at the end of a file are passed over, and the gone writer's start is still ended.</summary>
    [Test]
    public async Task AFileEndingInTornBytes_StillRecovers()
    {
        LockFileOf("gone");
        WriteAs("gone", November, Start("op-1"));
        File.AppendAllBytes(Path.Combine(_format, November), "{\"v\":1,\"seq\""u8.ToArray());

        Assert.That(await Sink().OpenAsync(CancellationToken.None), Is.EqualTo(1));
    }

    /// <summary>
    /// Two openings at once on one folder end a gone writer's start once between them, and claim the folder once: the
    /// start, the claim and the end.
    /// </summary>
    [Test]
    public async Task TwoRecoveriesAtOnce_EndAStartOnce()
    {
        LockFileOf("gone");
        WriteAs("gone", November, Start("op-1"));

        int[] ended = await Task.WhenAll(Sink().OpenAsync(CancellationToken.None),
            Sink().OpenAsync(CancellationToken.None));

        Assert.That((ended.Sum(), LinesIn(November)), Is.EqualTo((1, 3)));
        Assert.That(HasLockFile("gone"), Is.False, "deleted once between them, and neither failed");
    }

    /// <summary>A gone writer's lock file goes once its start is ended, so the folder doesn't fill with them.</summary>
    [Test]
    public async Task AGoneWritersLockFile_IsRemoved_OnceItsStartIsEnded()
    {
        LockFileOf("gone");
        WriteAs("gone", November, Start("op-1"));

        int ended = await Sink().OpenAsync(CancellationToken.None);

        Assert.That((ended, HasLockFile("gone")), Is.EqualTo((1, false)));
    }

    /// <summary>A gone writer that left nothing open loses its lock file too.</summary>
    [Test]
    public async Task AGoneWriterWithNothingOpen_LosesItsLockFile()
    {
        LockFileOf("gone");
        WriteAs("gone", November, Start("op-1"));
        WriteAs("gone", November, Start("op-1") with
        {
            Stage = AuditStage.Ended,
            Outcome = AuditOutcome.Ran
        });

        await Sink().OpenAsync(CancellationToken.None);

        Assert.That(HasLockFile("gone"), Is.False);
    }

    /// <summary>A live writer's lock file stays, even when it has nothing open.</summary>
    [Test]
    public async Task ALiveWritersLockFile_Stays()
    {
        LockFileOf("live");
        _locks.HeldElsewhere.Add(WriterLock.FileName("live"));
        WriteAs("live", November, Start("op-1"));
        WriteAs("live", November, Start("op-1") with
        {
            Stage = AuditStage.Ended,
            Outcome = AuditOutcome.Ran
        });

        await Sink().OpenAsync(CancellationToken.None);

        Assert.That(HasLockFile("live"), Is.True);
    }

    /// <summary>
    /// A lock file no line names stays: a starting process makes its file before it locks it, so for a moment it
    /// looks free.
    /// </summary>
    [Test]
    public async Task ALockFileNoLineNames_Stays()
    {
        LockFileOf("starting");

        await Sink().OpenAsync(CancellationToken.None);

        Assert.That(HasLockFile("starting"), Is.True);
    }

    /// <summary>
    /// A writer id that isn't a plain name, one that walks out of its file name, never steers the clean-up at another
    /// file: the append lock and a lock file under another name stay.
    /// </summary>
    [TestCase("x/../append")]
    [TestCase("x/../writer-other")]
    public async Task AWriterIdThatWalksOutOfItsName_DeletesNothing(string writer)
    {
        LockFileOf("other");
        WriteAs(writer, November, Start("op-1") with
        {
            Stage = AuditStage.Ended,
            Outcome = AuditOutcome.Ran
        });
        ChainedAuditSink sink = Sink();
        await sink.WriteAsync(Start("op-2"), CancellationToken.None);

        await Sink().OpenAsync(CancellationToken.None);

        bool appendLockStays = File.Exists(Path.Combine(_format, "append.lock"));
        Assert.That((appendLockStays, HasLockFile("other")), Is.EqualTo((true, true)));
        Assert.That(_locks.Probed, Is.Empty, "no lock under another name is even taken, on any system");
    }

    /// <summary>
    /// A start whose writer id walks out of its file name can't be asked whether it lives, so it is refused.
    /// </summary>
    [Test]
    public void AStartWhoseWriterIdWalksOutOfItsName_IsRefused()
    {
        WriteAs("x/../append", November, Start("op-1"));

        AuditUnavailableException? failed =
            Assert.CatchAsync<AuditUnavailableException>(() => Sink().OpenAsync(CancellationToken.None));

        Assert.That(failed?.Message, Does.Contain("op-1"));
        Assert.That(_locks.Probed, Is.Empty);
    }

    /// <summary>
    /// A gone writer that opened the record and called no tool is named only by its claim, and loses its lock file
    /// too.
    /// </summary>
    [Test]
    public async Task AGoneWriterNamedOnlyByItsClaim_LosesItsLockFile()
    {
        LockFileOf("gone");
        WriteAs("gone", November,
            AuditEvent.WriterClaim.Of(Now, OsFamily.Linux, AuditStoreKind.File, null,
                AuditGuarantee.For(linux: true, fileSystem: null)));

        await Sink().OpenAsync(CancellationToken.None);

        Assert.That(HasLockFile("gone"), Is.False);
    }

    /// <summary>
    /// A lock file that can't be taken when it is cleared up is left, and the opening still succeeds.
    /// </summary>
    [Test]
    public async Task ALockFileThatCantBeTaken_IsLeft_AndTheOpeningSucceeds()
    {
        LockFileOf("gone");
        WriteAs("gone", November, Start("op-1"));
        _locks.FailingAfterFirstLook.Add(WriterLock.FileName("gone"));

        int ended = await Sink().OpenAsync(CancellationToken.None);

        Assert.That((ended, HasLockFile("gone")), Is.EqualTo((1, true)));
    }

    /// <summary>
    /// A writer alive at the opening keeps its file and its open start; the next opening after it is gone ends the
    /// start, then removes the file.
    /// </summary>
    [Test]
    public async Task AWriterAliveAtOneOpening_IsCleanedUpAtTheNextAfterItIsGone()
    {
        LockFileOf("later");
        _locks.HeldElsewhere.Add(WriterLock.FileName("later"));
        WriteAs("later", November, Start("op-1"));

        int whileAlive = await Sink().OpenAsync(CancellationToken.None);
        bool keptWhileAlive = HasLockFile("later");
        _locks.HeldElsewhere.Clear();
        int onceGone = await Sink().OpenAsync(CancellationToken.None);

        Assert.That((whileAlive, keptWhileAlive, onceGone, HasLockFile("later")), Is.EqualTo((0, true, 1, false)));
    }

    /// <summary>The store on the test's folder, its locks the test's, its clock at noon.</summary>
    private AuditFileStore Store() =>
        AuditFileStore.Create(_folder, _locks, new RecordingFolderSync(), new FakeTimeProvider(Now), new HostLimits());

    /// <summary>The audit record over a store on the test's folder.</summary>
    private ChainedAuditSink Sink() => new(Store());

    /// <summary>A line written as another writer would have, chained on from the lines before it.</summary>
    private void WriteAs(string writer, string fileName, AuditEvent record) =>
        WriteLine(fileName, AuditJson.BytesOf(record with { Writer = writer }));

    /// <summary>A line holding these record bytes, whatever they hold, chained on from the lines before it.</summary>
    private void WriteLine(string fileName, byte[] record)
    {
        AuditLine line = AuditEnvelope.Write(_tip, record);
        File.AppendAllBytes(Path.Combine(_format, fileName), [.. line.Bytes, (byte)'\n']);
        _tip = line.Tip;
    }

    /// <summary>A writer's lock file left in the folder, which no process holds.</summary>
    private void LockFileOf(string writer) =>
        File.WriteAllBytes(Path.Combine(_format, WriterLock.FileName(writer)), []);

    /// <summary>Whether a writer's lock file is still in the folder.</summary>
    private bool HasLockFile(string writer) => File.Exists(Path.Combine(_format, WriterLock.FileName(writer)));

    /// <summary>The tool calls of a month's file, in order, its writers' claims left out.</summary>
    private List<AuditEvent.ToolCall> Records(string fileName) =>
    [
        .. AuditFileLines.Of(Path.Combine(_format, fileName)).Select(line =>
            AuditEnvelope.TryRead(line.Bytes, out AuditLine? read, out _)
                ? JsonSerializer.Deserialize<AuditEvent>(read.RecordBytes, AuditJson.Options)!
                : throw new AssertionException($"line {line.Number} doesn't read")).OfType<AuditEvent.ToolCall>(),
    ];

    /// <summary>How many lines a month's file holds, claims and calls alike.</summary>
    private int LinesIn(string fileName) => AuditFileLines.Of(Path.Combine(_format, fileName)).Count();

    /// <summary>An effect's start, the same for every operation but its id.</summary>
    private static AuditEvent.ToolCall Start(string operation) => new(operation, "call-1", "GitPush",
        new AuditEffect(ReadOnly: false, Destructive: true, Idempotent: false, OpenWorld: true,
            Source: EffectSource.Declared), [], "5f1a0c3b9d2e4a68", AuditStage.Started,
        Outcome: null, "s-1", 1, "cli", AuditAttribution.Ungated,
        new DateTimeOffset(2026, 11, 30, 11, 0, 0, TimeSpan.Zero));

    /// <summary>The host's policy refusing another call in the same turn.</summary>
    private static AuditEvent.Decision Refusal() => new("s-1", 1, "cli", "call-2", Request: null, "GitPush",
        DecisionKind.Refused, FirstRequest: null, AuditAttribution.Ungated, [], "5f1a0c3b9d2e4a68",
        new DateTimeOffset(2026, 11, 30, 11, 0, 1, TimeSpan.Zero));
}
