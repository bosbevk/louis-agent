using System.Text;
using LouisAgent.Core.Audit.Files;
using LouisAgent.Core.Audit.Integrity;
using LouisAgent.Core.Audit.Integrity.Reading;
using LouisAgent.Core.Audit.Platform;
using LouisAgent.Core.Audit.Records;
using LouisAgent.Core.Audit.Records.Attribution;
using LouisAgent.Core.Audit.Verification;
using LouisAgent.Core.Config.Choices;

namespace LouisAgent.Core.Tests.Audit.Verification;

/// <summary>
/// The verifier reads every record of the chain strictly and gives each writer's claim for its lines: a record
/// inside a sound envelope that doesn't read breaks the chain with the reader's reason, and lines written before a
/// writer's claim, or by a sink never opened, have none.
/// </summary>
public class AuditVerifierWritersTests
{
    private const string Month = "audit-2026-12.jsonl";
    private const byte NewLine = (byte)'\n';

    private string _audit = "";
    private string _folder = "";
    private ChainTip _tip = ChainTip.Start;

    /// <summary>An audit folder of the test's own with its format's folder, empty, and a chain not yet begun.</summary>
    [SetUp]
    public void MakeTheFolder()
    {
        _audit = Directory.CreateTempSubdirectory("audit-writers-").FullName;
        _folder = Directory.CreateDirectory(AuditFormat.FolderIn(_audit)).FullName;
        _tip = ChainTip.Start;
    }

    /// <summary>Takes the folder away again.</summary>
    [TearDown]
    public void RemoveTheFolder() => Directory.Delete(_audit, recursive: true);

    /// <summary>
    /// A line with a sound envelope round a record of a kind no writer writes, or round a call with its writer left
    /// out, breaks the chain there with the reader's reason: it is never read as a line with no claim.
    /// </summary>
    [TestCase("""{"kind":"mystery","schema":1,"writer":"w"}""", "mystery")]
    [TestCase(WriterLeftOut, "writer")]
    public void ARecordThatDoesntRead_BreaksTheChain_WithTheReadersReason(string record, string named)
    {
        WriteAs("w", Call("op-1"));
        WriteLine(Encoding.UTF8.GetBytes(record == WriterLeftOut ? CallWithoutItsWriter() : record));

        AuditVerdict verdict = AuditVerifier.Verify(_audit);

        Assert.Multiple(() =>
        {
            Assert.That(verdict.Break! with { Reason = null },
                Is.EqualTo(new ChainBreak(Month, 2, 2, ChainProblem.RecordUnreadable, Envelope: null)));
            Assert.That(verdict.Break?.Reason, Does.Contain(named));
            Assert.That(verdict.Lines, Is.EqualTo(1));
        });
    }

    /// <summary>
    /// A writer's claim covers its lines from the claim on; its lines before it, and another writer's that never
    /// opened the folder, have none.
    /// </summary>
    [Test]
    public void AWritersClaim_CoversItsLinesFromTheClaimOn()
    {
        WriteAs("w", Call("op-1"));
        WriteAs("w", Claim("ext4"));
        WriteAs("w", Call("op-2"));
        WriteAs("never-opened", Call("op-3"));
        WriteAs("w", Call("op-4"));

        AuditVerdict verdict = AuditVerifier.Verify(_audit);

        Assert.That(verdict.Writers, Is.EqualTo((AuditVerdict.WriterLines[])
        [
            new("w", null, 1),
            new("w", Claim("ext4") with { Writer = "w" }, 3),
            new("never-opened", null, 1)
        ]));
    }

    /// <summary>A folder copied elsewhere names the file system its writer read it as, never the copy's.</summary>
    [Test]
    public void ACopiedFolder_StillNamesItsOldFileSystem()
    {
        WriteAs("w", Claim("cifs"));
        WriteAs("w", Call("op-1"));
        string copy = Directory.CreateTempSubdirectory("audit-copy-").FullName;
        try
        {
            string format = Directory.CreateDirectory(AuditFormat.FolderIn(copy)).FullName;
            File.Copy(Path.Combine(_folder, Month), Path.Combine(format, Month));

            AuditVerdict verdict = AuditVerifier.Verify(copy);

            Assert.That(verdict.Writers.Single().Claim?.FileSystem, Is.EqualTo("cifs"));
        }
        finally
        {
            Directory.Delete(copy, recursive: true);
        }
    }

    /// <summary>A writer's claim edited afterwards breaks the chain at its own line.</summary>
    [Test]
    public void AnEditedClaim_BreaksTheChainWhereItIs()
    {
        WriteAs("w", Call("op-1"));
        WriteAs("w", Claim("cifs"));
        WriteAs("w", Call("op-2"));
        string file = Path.Combine(_folder, Month);
        File.WriteAllText(file, File.ReadAllText(file).Replace("cifs", "ext4", StringComparison.Ordinal),
            new UTF8Encoding(false));

        AuditVerdict verdict = AuditVerifier.Verify(_audit);

        Assert.That(verdict.Break, Is.EqualTo(new ChainBreak(Month, 2, 2, ChainProblem.LineUnreadable,
            EnvelopeProblem.HashMismatch)));
    }

    /// <summary>Every verdict says earlier formats weren't read, even one whose every line verifies.</summary>
    [Test]
    public void AWholeVerdict_SaysEarlierFormatsWerentRead()
    {
        WriteAs("w", Claim("ext4"));

        Assert.That(AuditVerifier.Verify(_audit).Limits, Does.Contain(AuditLimit.EarlierFormatsNotRead));
    }

    /// <summary>Stands in for a call's line with its writer taken out of the record.</summary>
    private const string WriterLeftOut = "a call with its writer left out";

    /// <summary>A call's record as the writer would have written it, its writer field taken out.</summary>
    private static string CallWithoutItsWriter() =>
        Encoding.UTF8.GetString(AuditJson.BytesOf(Call("op-2") with { Writer = "w" }))
            .Replace(",\"writer\":\"w\"", "", StringComparison.Ordinal);

    /// <summary>A line written as a writer would have, chained on from the lines before it.</summary>
    private void WriteAs(string writer, AuditEvent record) =>
        WriteLine(AuditJson.BytesOf(record with { Writer = writer }));

    /// <summary>A line holding these record bytes, whatever they hold, chained on from the lines before it.</summary>
    private void WriteLine(byte[] record)
    {
        AuditLine line = AuditEnvelope.Write(_tip, record);
        File.AppendAllBytes(Path.Combine(_folder, Month), [.. line.Bytes, NewLine]);
        _tip = line.Tip;
    }

    /// <summary>A writer's claim on Linux, of a folder read as this file system.</summary>
    private static AuditEvent.WriterClaim Claim(string fileSystem) =>
        AuditEvent.WriterClaim.Of(new DateTimeOffset(2026, 12, 1, 8, 0, 0, TimeSpan.Zero), OsFamily.Linux,
            AuditStoreKind.File, fileSystem, AuditGuarantee.For(linux: true, fileSystem));

    /// <summary>A call's end, the same for every record but its operation.</summary>
    private static AuditEvent.ToolCall Call(string operation) => new(operation, "call-1", "WriteFile",
        new AuditEffect(ReadOnly: false, Destructive: true, Idempotent: false, OpenWorld: false,
            Source: EffectSource.Declared), [], "5f1a0c3b9d2e4a68", AuditStage.Ended,
        AuditOutcome.Ran, "s-1", 1, "cli", AuditAttribution.Ungated,
        new DateTimeOffset(2026, 12, 1, 9, 0, 0, TimeSpan.Zero));
}
