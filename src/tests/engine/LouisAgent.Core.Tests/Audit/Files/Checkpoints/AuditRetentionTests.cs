using LouisAgent.Core.Audit.Files;
using LouisAgent.Core.Audit.Files.Checkpoints;
using LouisAgent.Core.Audit.Integrity;
using LouisAgent.Core.Audit.Platform;
using LouisAgent.Core.Audit.Records;
using LouisAgent.Core.Audit.Sinks;
using LouisAgent.Core.Audit.Verification;
using LouisAgent.Core.Config.Choices;
using LouisAgent.Core.Config.Limits;
using Microsoft.Extensions.Time.Testing;

namespace LouisAgent.Core.Tests.Audit.Files.Checkpoints;

/// <summary>Recovery can resume at a checked checkpoint and retire whole months without losing the chain.</summary>
public class AuditRetentionTests
{
    private const string October = "audit-2026-10.jsonl";
    private const string November = "audit-2026-11.jsonl";
    private static readonly DateTimeOffset Now = new(2026, 11, 30, 12, 0, 0, TimeSpan.Zero);
    private string _root = null!;
    private string _format = null!;
    private ChainTip _tip = null!;

    /// <summary>Creates a fresh format folder for the audit files.</summary>
    [SetUp]
    public void CreateFolder()
    {
        _root = Directory.CreateTempSubdirectory("audit-retention-").FullName;
        _format = Directory.CreateDirectory(AuditFormat.FolderIn(_root)).FullName;
        _tip = ChainTip.Start;
    }

    /// <summary>Removes the fixture after its assertions.</summary>
    [TearDown]
    public void RemoveFolder() => Directory.Delete(_root, recursive: true);

    /// <summary>A valid checkpoint skips old records while explicit verification still reads them.</summary>
    [Test]
    public async Task AValidCheckpoint_SkipsHistoricalRecords()
    {
        AppendClaim(October);
        AppendClaim(November);
        Assert.That(await Sink().OpenAsync(CancellationToken.None), Is.Zero);
        Assert.That(File.Exists(Path.Combine(_format, AuditCheckpoint.FileName)), Is.True);

        AuditLine unreadableRecord = AuditEnvelope.Write(ChainTip.Start, "{}"u8.ToArray());
        File.WriteAllBytes(Path.Combine(_format, October), [.. unreadableRecord.Bytes, (byte)'\n']);
        Assert.That(await Sink().OpenAsync(CancellationToken.None), Is.Zero);
        Assert.That(AuditVerifier.Verify(_root).IsIntact, Is.False);

        await File.WriteAllTextAsync(Path.Combine(_format, AuditCheckpoint.FileName), "{", CancellationToken.None);
        Assert.CatchAsync<AuditUnavailableException>(() => Sink().OpenAsync(CancellationToken.None));
    }

    /// <summary>Retention keeps the first needed month and verifies the chain from the durable anchor.</summary>
    [TestCase(false)]
    [TestCase(true)]
    public async Task ASavedAnchor_AllowsRetentionToResumeAfterInterruption(bool interrupt)
    {
        AppendClaim(October);
        AppendClaim(November);
        var sync = new InterruptedAnchorSync { Interrupt = interrupt };
        await Sink().OpenAsync(CancellationToken.None);
        var checkpoint = AuditMetadata.Read<AuditCheckpoint>(_format, AuditCheckpoint.FileName, false)!;
        if (interrupt)
        {
            Assert.Throws<IOException>(() => AuditRetention.Apply(_format, checkpoint.Resume, Now, 1, sync));
            Assert.That(File.Exists(Path.Combine(_format, October)), Is.True);
            Assert.That(AuditVerifier.Verify(_root).RetainedFromSequence, Is.EqualTo(2));
        }

        AuditRetention.Apply(_format, checkpoint.Resume, Now, 1, new RecordingFolderSync());
        var verdict = AuditVerifier.Verify(_root);
        Assert.Multiple(() =>
        {
            Assert.That(File.Exists(Path.Combine(_format, October)), Is.False);
            Assert.That(File.Exists(Path.Combine(_format, November)), Is.True);
            Assert.That(verdict.IsIntact, Is.True);
            Assert.That(verdict.RetainedFromSequence, Is.EqualTo(2));
            Assert.That(verdict.Limits, Does.Contain(AuditLimit.RetainedHeadNotProved));
        });
    }

    /// <summary>Writes a strictly valid record so both recovery and the verifier can read the fixture.</summary>
    private void AppendClaim(string segment)
    {
        var record = AuditEvent.WriterClaim.Of(Now, OsFamily.Linux, AuditStoreKind.File, "ext4",
            AuditGuarantee.For(linux: true, fileSystem: "ext4")) with
        {
            Writer = "fixture"
        };
        AuditLine line = AuditEnvelope.Write(_tip, AuditJson.BytesOf(record));
        File.AppendAllBytes(Path.Combine(_format, segment), [.. line.Bytes, (byte)'\n']);
        _tip = line.Tip;
    }

    /// <summary>Opens the same synthetic store with the requested retention and sync behavior.</summary>
    private ChainedAuditSink Sink(int months = 0, IFolderSync? sync = null) =>
        new(AuditFileStore.Create(_root, new OsFileLock(), sync ?? new RecordingFolderSync(),
            new FakeTimeProvider(Now), new HostLimits { AuditRetentionMonths = months }));

    /// <summary>Interrupts the directory flush after the anchor rename and before any deletion.</summary>
    private sealed class InterruptedAnchorSync : IFolderSync
    {
        public bool Interrupt { get; init; }

        public void Sync(string folder)
        {
            if (Interrupt && File.Exists(Path.Combine(folder, "retention-anchor.json")))
                throw new IOException("Interrupted after the anchor rename.");
        }
    }
}
