using LouisAgent.Core.Audit.Files;
using LouisAgent.Core.Audit.Integrity;
using LouisAgent.Core.Audit.Platform;
using LouisAgent.Core.Audit.Records;
using LouisAgent.Core.Audit.Records.Attribution;
using LouisAgent.Core.Config.Choices;

namespace LouisAgent.AuditCheck.Tests;

/// <summary>
/// Makes an audit folder the way a writer would leave it, line by line, so a test can edit, tear or leave out any
/// part of it. It is the tool's own tests' helper, apart from core's, since core's are private to core.
/// </summary>
public sealed class AuditFolderMaker : IDisposable
{
    /// <summary>The month's file every line goes into.</summary>
    public const string Month = "audit-2026-12.jsonl";

    private const byte NewLine = (byte)'\n';

    private static readonly DateTimeOffset ClaimedAt = new(2026, 12, 1, 8, 0, 0, TimeSpan.Zero);

    private ChainTip _tip = ChainTip.Start;

    /// <summary>Makes an empty audit folder with its format's folder inside it.</summary>
    public AuditFolderMaker()
    {
        Audit = Directory.CreateTempSubdirectory("audit-check-").FullName;
        Format = Directory.CreateDirectory(AuditFormat.FolderIn(Audit)).FullName;
    }

    /// <summary>The audit folder: what the tool is given.</summary>
    public string Audit { get; }

    /// <summary>The format's folder inside it, holding the month's file.</summary>
    public string Format { get; }

    /// <summary>The month's file.</summary>
    public string MonthFile => Path.Combine(Format, Month);

    /// <summary>Writes a claim by this writer, of a file store on the operating system and file system it names.</summary>
    public AuditFolderMaker Claim(string writer, OsFamily os, string fileSystem)
    {
        var claim = AuditEvent.WriterClaim.Of(ClaimedAt, os, AuditStoreKind.File, fileSystem,
            AuditGuarantee.For(os == OsFamily.Linux, fileSystem));
        return Write(claim with { Writer = writer });
    }

    /// <summary>Writes a claim by this writer, of a database store on the operating system it names.</summary>
    public AuditFolderMaker ClaimInDatabase(string writer, OsFamily os)
    {
        var claim = AuditEvent.WriterClaim.Of(ClaimedAt, os, AuditStoreKind.Mongo, null, AuditGuarantee.Acknowledged);
        return Write(claim with { Writer = writer });
    }

    /// <summary>Writes a call by this writer.</summary>
    public AuditFolderMaker Call(string writer, string operation) => Write(new AuditEvent.ToolCall(operation,
        "call-1", "WriteFile",
        new AuditEffect(ReadOnly: false, Destructive: true, Idempotent: false, OpenWorld: false,
            Source: EffectSource.Declared), [], "5f1a0c3b9d2e4a68", AuditStage.Ended, AuditOutcome.Ran, "s-1", 1,
        "cli", AuditAttribution.Ungated, new DateTimeOffset(2026, 12, 1, 9, 0, 0, TimeSpan.Zero))
    {
        Writer = writer
    });

    /// <summary>Changes one text inside the month's file, so the line holding it no longer matches its hash.</summary>
    public AuditFolderMaker Edit(string from, string to)
    {
        File.WriteAllText(MonthFile, File.ReadAllText(MonthFile).Replace(from, to, StringComparison.Ordinal));
        return this;
    }

    /// <summary>Leaves a write cut off at the end of the month's file: some bytes of a line and no end.</summary>
    public AuditFolderMaker TearTheEnd()
    {
        File.AppendAllBytes(MonthFile, "{\"v\":1,\"seq\":"u8.ToArray());
        return this;
    }

    /// <summary>Takes the folder away.</summary>
    public void Dispose() => Directory.Delete(Audit, recursive: true);

    /// <summary>Appends one record to the month's file as the next line of the chain.</summary>
    private AuditFolderMaker Write(AuditEvent record)
    {
        AuditLine line = AuditEnvelope.Write(_tip, AuditJson.BytesOf(record));
        File.AppendAllBytes(MonthFile, [.. line.Bytes, NewLine]);
        _tip = line.Tip;
        return this;
    }
}
