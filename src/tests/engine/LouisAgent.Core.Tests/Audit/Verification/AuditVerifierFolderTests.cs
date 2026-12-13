using LouisAgent.Core.Audit.Files;
using LouisAgent.Core.Audit.Files.Segments;
using LouisAgent.Core.Audit.Platform;
using LouisAgent.Core.Audit.Records;
using LouisAgent.Core.Audit.Records.Attribution;
using LouisAgent.Core.Audit.Sinks;
using LouisAgent.Core.Audit.Verification;
using LouisAgent.Core.Config.Limits;

namespace LouisAgent.Core.Tests.Audit.Verification;

/// <summary>
/// The verifier is given an audit folder and reads this format's folder inside it. An audit folder with no record of
/// this format, or a format's folder holding no segment, is refused rather than called intact.
/// </summary>
public class AuditVerifierFolderTests
{
    private const string November = "audit-2026-11.jsonl";

    private string _base = "";
    private string _audit = "";

    /// <summary>A folder of the test's own, with no audit folder in it yet.</summary>
    [SetUp]
    public void MakeTheBase()
    {
        _base = Directory.CreateTempSubdirectory("audit-verify-folder-").FullName;
        _audit = Path.Combine(_base, "audit");
    }

    /// <summary>Takes the folder away again.</summary>
    [TearDown]
    public void RemoveTheBase() => Directory.Delete(_base, recursive: true);

    /// <summary>
    /// A copy of an audit folder's record verifies as the original does, given only the copy's folder.
    /// </summary>
    [Test]
    public async Task ACopiedAuditFolder_VerifiesAsTheOriginal()
    {
        var sink = new ChainedAuditSink(AuditFileStore.Create(_audit, new OsFileLock(), new OsFolderSync(),
            TimeProvider.System, new HostLimits()));
        await sink.WriteAsync(Record("op-1"), CancellationToken.None);
        await sink.WriteAsync(Record("op-2"), CancellationToken.None);
        string copy = Path.Combine(_base, "copy");
        string copied = Directory.CreateDirectory(AuditFormat.FolderIn(copy)).FullName;
        foreach (string segment in AuditSegments.All(AuditFormat.FolderIn(_audit)))
            File.Copy(segment, Path.Combine(copied, Path.GetFileName(segment)));

        AuditVerdict verdict = AuditVerifier.Verify(copy);

        Assert.Multiple(() =>
        {
            Assert.That(verdict, Is.EqualTo(AuditVerifier.Verify(_audit)));
            Assert.That((verdict.Lines, verdict.IsIntact), Is.EqualTo((2, true)));
        });
    }

    /// <summary>
    /// An audit folder with no folder of this format is refused, naming both, and saying an earlier format's lines
    /// at its top aren't read.
    /// </summary>
    [Test]
    public void AnAuditFolderWithNoFormatsFolder_IsRefused_NamingIt()
    {
        Directory.CreateDirectory(_audit);
        File.WriteAllText(Path.Combine(_audit, November), "an earlier format's line\n");

        Assert.That(() => AuditVerifier.Verify(_audit), Throws.InvalidOperationException.With.Message
            .Contains(_audit).And.Message.Contains(AuditFormat.Folder).And.Message.Contains("earlier formats"));
    }

    /// <summary>
    /// A format's folder with no segment, empty or holding other files, is refused, naming it: a store that opened
    /// writes a line, so this record never finished opening or lost its lines.
    /// </summary>
    [TestCase("", TestName = "An empty format folder")]
    [TestCase("append.lock,notes.txt", TestName = "A format folder holding files but no segment")]
    public void AFormatsFolderWithNoSegment_IsRefused_NamingIt(string files)
    {
        string format = Directory.CreateDirectory(AuditFormat.FolderIn(_audit)).FullName;
        foreach (string file in files.Split(',', StringSplitOptions.RemoveEmptyEntries))
            File.WriteAllText(Path.Combine(format, file), "");

        Assert.That(() => AuditVerifier.Verify(_audit),
            Throws.InvalidOperationException.With.Message.Contains(format).And.Message.Contains("no segment"));
    }

    /// <summary>A call's end, the same for every number but its operation.</summary>
    private static AuditEvent.ToolCall Record(string operation) => new(operation, "call-1", "WriteFile",
        new AuditEffect(ReadOnly: false, Destructive: true, Idempotent: false, OpenWorld: false,
            Source: EffectSource.Declared), [], "5f1a0c3b9d2e4a68", AuditStage.Ended,
        AuditOutcome.Ran, "s-1", 1, "cli", AuditAttribution.Ungated, DateTimeOffset.UtcNow);
}
