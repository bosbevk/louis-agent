using System.Text.Json;
using LouisAgent.Core.Audit.Files;
using LouisAgent.Core.Audit.Files.Segments;
using LouisAgent.Core.Audit.Integrity;
using LouisAgent.Core.Audit.Records;
using LouisAgent.Core.Audit.Sinks;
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
    private ChainTip _tip = ChainTip.Start;
    private HeldLocks _locks = null!;

    /// <summary>An audit folder of the test's own, with no line in it yet.</summary>
    [SetUp]
    public void MakeTheFolder()
    {
        _folder = Directory.CreateTempSubdirectory("audit-recovery-").FullName;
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

        int ended = await sink.RecoverAsync(CancellationToken.None);
        int again = await sink.RecoverAsync(CancellationToken.None);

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

        int ended = await Sink().RecoverAsync(CancellationToken.None);

        Assert.That((ended, Records(November).Count), Is.EqualTo((0, 1)));
    }

    /// <summary>This writer's own start is left, its lock file never opened: on Linux that would let it go.</summary>
    [Test]
    public async Task ItsOwnStart_IsLeft_AndItsLockFileNeverOpened()
    {
        ChainedAuditSink sink = Sink();
        await sink.WriteAsync(Start("op-1"), CancellationToken.None);

        int ended = await sink.RecoverAsync(CancellationToken.None);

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

        Assert.That(await Sink().RecoverAsync(CancellationToken.None), Is.Zero);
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

        int ended = await Sink().RecoverAsync(CancellationToken.None);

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
            Assert.CatchAsync<AuditUnavailableException>(() => sink.RecoverAsync(CancellationToken.None));

        Assert.Multiple(() =>
        {
            Assert.That(failed?.Message, Does.Contain(WriterLock.FileName("vanished")).And.Contain("op-1"));
            Assert.That(Records(November), Has.Count.EqualTo(1));
            Assert.That(sink.EnsureReady, Throws.Nothing);
        });
    }

    /// <summary>Two recoveries at once on one folder end a gone writer's start once between them.</summary>
    [Test]
    public async Task TwoRecoveriesAtOnce_EndAStartOnce()
    {
        LockFileOf("gone");
        WriteAs("gone", November, Start("op-1"));

        int[] ended = await Task.WhenAll(Sink().RecoverAsync(CancellationToken.None),
            Sink().RecoverAsync(CancellationToken.None));

        Assert.That((ended.Sum(), Records(November).Count), Is.EqualTo((1, 2)));
    }

    /// <summary>The store on the test's folder, its locks the test's, its clock at noon.</summary>
    private AuditFileStore Store() =>
        AuditFileStore.Create(_folder, _locks, new RecordingFolderSync(), new FakeTimeProvider(Now), new HostLimits());

    /// <summary>The audit record over a store on the test's folder.</summary>
    private ChainedAuditSink Sink() => new(Store());

    /// <summary>A line written as another writer would have, chained on from the lines before it.</summary>
    private void WriteAs(string writer, string fileName, AuditEvent record)
    {
        AuditLine line = AuditEnvelope.Write(_tip, AuditJson.BytesOf(record with { Writer = writer }));
        File.AppendAllBytes(Path.Combine(_folder, fileName), [.. line.Bytes, (byte)'\n']);
        _tip = line.Tip;
    }

    /// <summary>A writer's lock file left in the folder, which no process holds.</summary>
    private void LockFileOf(string writer) =>
        File.WriteAllBytes(Path.Combine(_folder, WriterLock.FileName(writer)), []);

    /// <summary>The tool calls of a month's file, in order.</summary>
    private List<AuditEvent.ToolCall> Records(string fileName) =>
    [
        .. AuditFileLines.Of(Path.Combine(_folder, fileName)).Select(line =>
            AuditEnvelope.TryRead(line.Bytes, out AuditLine? read, out _)
                ? (AuditEvent.ToolCall)JsonSerializer.Deserialize<AuditEvent>(read.RecordBytes, AuditJson.Options)!
                : throw new AssertionException($"line {line.Number} doesn't read")),
    ];

    /// <summary>An effect's start, the same for every operation but its id.</summary>
    private static AuditEvent.ToolCall Start(string operation) => new(operation, "call-1", "GitPush",
        new AuditEffect(ReadOnly: false, Destructive: true, Idempotent: false, OpenWorld: true), AuditStage.Started,
        Outcome: null, "s-1", 1, "cli", new DateTimeOffset(2026, 11, 30, 11, 0, 0, TimeSpan.Zero));
}
