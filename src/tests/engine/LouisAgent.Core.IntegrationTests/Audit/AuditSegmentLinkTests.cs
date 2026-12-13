using LouisAgent.Core.Audit.Files;
using LouisAgent.Core.Audit.Files.Segments;
using LouisAgent.Core.Audit.Platform;
using LouisAgent.Core.Audit.Records;
using LouisAgent.Core.Audit.Records.Attribution;
using LouisAgent.Core.Audit.Sinks;
using LouisAgent.Core.Audit.Verification;
using LouisAgent.Core.Config.Limits;

namespace LouisAgent.Core.IntegrationTests.Audit;

/// <summary>
/// A segment of the record that is a file link is never read or written through: the verifier, the store's opening
/// and its next write each refuse it, naming it, whether it leads to a whole segment elsewhere or to nothing.
/// </summary>
[Category("Integration")]
public class AuditSegmentLinkTests
{
    private string _base = "";
    private string _audit = "";
    private ChainedAuditSink _sink = null!;

    /// <summary>An audit folder whose store is open, before any link is in it.</summary>
    [SetUp]
    public void OpenTheStore()
    {
        _base = Directory.CreateTempSubdirectory("audit-segment-link-").FullName;
        _audit = Path.Combine(_base, "audit");
        _sink = new ChainedAuditSink(Open(_audit));
    }

    /// <summary>Takes the folder away; a file link goes as a file does, never what it leads to.</summary>
    [TearDown]
    public void RemoveTheBase() => Directory.Delete(_base, recursive: true);

    /// <summary>A segment linked to another record's whole segment is refused, and that segment is untouched.</summary>
    [Test]
    public async Task ASegmentLinkedToAWholeSegmentElsewhere_IsRefused()
    {
        await new ChainedAuditSink(Open(Path.Combine(_base, "other"))).WriteAsync(Record(), CancellationToken.None);
        string outside = AuditSegments.All(AuditFormat.FolderIn(Path.Combine(_base, "other"))).Single();
        byte[] before = File.ReadAllBytes(outside);

        string segment = LinkSegment(outside);

        AssertRefusedEverywhere(segment);
        Assert.That(File.ReadAllBytes(outside), Is.EqualTo(before));
    }

    /// <summary>A segment linked to nothing is refused, and nothing is made where it leads.</summary>
    [Test]
    public void ASegmentLinkedToNothing_IsRefused()
    {
        string gone = Path.Combine(_base, "gone.jsonl");

        string segment = LinkSegment(gone);

        AssertRefusedEverywhere(segment);
        Assert.That(gone, Does.Not.Exist);
    }

    // The verifier, a store opened now and the store opened before the link came each refuse it, naming it.
    private void AssertRefusedEverywhere(string segment)
    {
        Assert.Multiple(() =>
        {
            Assert.That(() => AuditVerifier.Verify(_audit),
                Throws.InvalidOperationException.With.Message.Contains($"{segment} is a link"));
            Assert.That(() => Open(_audit),
                Throws.InvalidOperationException.With.Message.Contains($"{segment} is a link"));
            Assert.That(async () => await _sink.WriteAsync(Record(), CancellationToken.None),
                Throws.InstanceOf<AuditUnavailableException>().With.Message.Contains($"{segment} is a link"));
        });
    }

    /// <summary>
    /// Links this month's segment of the audit folder to the target, or skips where no link can be made.
    /// </summary>
    private string LinkSegment(string target)
    {
        string link = Path.Combine(AuditFormat.FolderIn(_audit), AuditSegments.FileName(DateTimeOffset.UtcNow));
        bool made;
        try
        {
            File.CreateSymbolicLink(link, target);
            made = true;
        }
        catch (Exception failure) when (failure is IOException or UnauthorizedAccessException)
        {
            made = false;
        }

        Outside.Tool(made, "This machine can't make a symbolic link (Windows needs Developer Mode for one)");
        return link;
    }

    /// <summary>Opens the default store on the folder, with this OS's lock and sync.</summary>
    private static AuditFileStore Open(string folder) =>
        AuditFileStore.Create(folder, new OsFileLock(), new OsFolderSync(), TimeProvider.System, new HostLimits());

    /// <summary>A call's start, at this moment.</summary>
    private static AuditEvent.ToolCall Record() => new("op-1", "call-1", "WriteFile",
        new AuditEffect(ReadOnly: false, Destructive: true, Idempotent: false, OpenWorld: false,
            Source: EffectSource.Declared), [], "5f1a0c3b9d2e4a68", AuditStage.Started,
        Outcome: null, "s-1", 1, "cli", AuditAttribution.Ungated, DateTimeOffset.UtcNow);
}
