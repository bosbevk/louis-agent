using System.Text;
using LouisAgent.Core.Audit.Files;
using LouisAgent.Core.Audit.Integrity;
using LouisAgent.Core.Audit.Integrity.Reading;
using LouisAgent.Core.Audit.Records;
using LouisAgent.Core.Audit.Records.Arguments;
using LouisAgent.Core.Audit.Records.Attribution;
using LouisAgent.Core.Audit.Records.Decisions;
using LouisAgent.Core.Audit.Verification;

namespace LouisAgent.Core.Tests.Audit.Verification;

/// <summary>
/// The verifier walks the folder's lines as they are on the disk and names the first place the chain breaks: the
/// file, the line and the sequence due there. A torn last line is torn, not an edit, and a record whose last lines
/// were cut off still reads as intact, which no chain can tell.
/// </summary>
public class AuditVerifierTests
{
    private const string November = "audit-2026-11.jsonl";
    private const string December = "audit-2026-12.jsonl";
    private const string SecondOfNovember = "audit-2026-11.2.jsonl";
    private const string ThirdOfNovember = "audit-2026-11.3.jsonl";
    private const byte NewLine = (byte)'\n';

    private string _audit = "";
    private string _folder = "";
    private ChainTip _tip = ChainTip.Start;

    /// <summary>
    /// An audit folder of the test's own with its format's folder, where the lines go, empty, and a chain not yet
    /// begun.
    /// </summary>
    [SetUp]
    public void MakeTheFolder()
    {
        _audit = Directory.CreateTempSubdirectory("audit-verify-").FullName;
        _folder = Directory.CreateDirectory(AuditFormat.FolderIn(_audit)).FullName;
        _tip = ChainTip.Start;
    }

    /// <summary>Takes the folder away again.</summary>
    [TearDown]
    public void RemoveTheFolder() => Directory.Delete(_audit, recursive: true);

    /// <summary>A record no one touched is intact across its months, and ends where its writer left it.</summary>
    [Test]
    public void AnUntouchedRecord_AcrossMonths_IsIntact()
    {
        Append(November, 3);
        Append(December, 2);

        AuditVerdict verdict = AuditVerifier.Verify(_audit);

        Assert.That(verdict, Is.EqualTo(Unclaimed(new AuditVerdict(5, _tip, Break: null, Tear: null))));
        Assert.That(verdict.IsIntact, Is.True);
    }

    /// <summary>A record changed with its hash left as it was is named at its own line, by its own hash.</summary>
    [Test]
    public void ALineChanged_ButNotItsHash_IsNamedAtThatLine()
    {
        Append(November, 3);

        Rewrite(November, lines => lines[1] = Replaced(lines[1], "op-2", "op-X"));
        AuditVerdict verdict = AuditVerifier.Verify(_audit);

        Assert.Multiple(() =>
        {
            Assert.That(verdict.Break,
                Is.EqualTo(new ChainBreak(November, 2, 2, ChainProblem.LineUnreadable, EnvelopeProblem.HashMismatch)));
            Assert.That(verdict.Lines, Is.EqualTo(1));
        });
    }

    /// <summary>A line written again with its hash computed again holds alone, so the line after it names it.</summary>
    [Test]
    public void ALineWrittenAgain_WithANewHash_BreaksTheChainAtTheLineAfter()
    {
        Append(November, 3);
        AuditLine first = Lines(November).Select(Read).First();

        AuditLine forged = AuditEnvelope.Write(first.Tip, AuditJson.BytesOf(Record("op-X")));
        Rewrite(November, lines => lines[1] = forged.Bytes);

        Assert.That(AuditVerifier.Verify(_audit).Break,
            Is.EqualTo(new ChainBreak(November, 3, 3, ChainProblem.PreviousNotTheLineBefore, null)));
    }

    /// <summary>Two lines swapped are named where the order first goes wrong.</summary>
    [Test]
    public void TwoLinesSwapped_AreNamedAtTheFirst()
    {
        Append(November, 3);

        Rewrite(November, lines => (lines[1], lines[2]) = (lines[2], lines[1]));

        Assert.That(AuditVerifier.Verify(_audit).Break,
            Is.EqualTo(new ChainBreak(November, 2, 2, ChainProblem.SequenceNotNext, null)));
    }

    /// <summary>A line taken out of the middle is missed at its place, though the lines after it are whole.</summary>
    [Test]
    public void ALineTakenOutOfTheMiddle_IsMissedAtItsPlace()
    {
        Append(November, 2);
        Append(December, 2);

        Rewrite(December, lines => lines.RemoveAt(0));

        Assert.That(AuditVerifier.Verify(_audit).Break,
            Is.EqualTo(new ChainBreak(December, 1, 3, ChainProblem.SequenceNotNext, null)));
    }

    /// <summary>A line with a field twice is refused, whatever its hash says.</summary>
    [Test]
    public void ALineWithAFieldTwice_IsRefused()
    {
        Append(November, 2);

        Rewrite(November, lines => lines[1] = Replaced(lines[1], """{"v":1,""", """{"v":1,"v":1,"""));

        Assert.That(AuditVerifier.Verify(_audit).Break,
            Is.EqualTo(new ChainBreak(November, 2, 2, ChainProblem.LineUnreadable, EnvelopeProblem.DuplicateField)));
    }

    /// <summary>A line with bytes after its envelope's end is refused, whatever its hash says.</summary>
    [Test]
    public void ALineWithBytesAfterItsEnd_IsRefused()
    {
        Append(November, 2);

        Rewrite(November, lines => lines[1] = [.. lines[1], .. " {}"u8]);

        Assert.That(AuditVerifier.Verify(_audit).Break,
            Is.EqualTo(new ChainBreak(November, 2, 2, ChainProblem.LineUnreadable, EnvelopeProblem.StrayBytes)));
    }

    /// <summary>A last line with no end is torn, as a cut-off write leaves it, and what is before is intact.</summary>
    [Test]
    public void ATornLastLine_IsTorn_NotAnEdit()
    {
        Append(November, 2);

        TornBytes torn = Tear(November, """{"v":1,"se""");
        AuditVerdict verdict = AuditVerifier.Verify(_audit);

        Assert.That(verdict,
            Is.EqualTo(Unclaimed(new AuditVerdict(2, _tip, null, new TornTail(November, 3, torn.Offset, 10)))));
        Assert.That(verdict.IsIntact, Is.True);
    }

    /// <summary>A torn line the next line doesn't name breaks the chain there: a tear may only go on by name.</summary>
    [Test]
    public void ATornLine_TheNextLineDoesntName_BreaksTheChainThere()
    {
        Append(November, 2);
        Tear(November, """{"v":1,"se""");
        Append(December, 1);

        Assert.That(AuditVerifier.Verify(_audit).Break,
            Is.EqualTo(new ChainBreak(December, 1, 3, ChainProblem.TornNotNamed, null)));
    }

    /// <summary>
    /// A torn line the next segment's first line names, by its file, offset, length and hash, holds: the chain goes
    /// on from the last whole line, and the record is intact.
    /// </summary>
    [Test]
    public void ATornLine_TheNextSegmentNames_Holds()
    {
        Append(November, 2);
        _tip = _tip with { Torn = [Tear(November, """{"v":1,"se""")] };
        Append(SecondOfNovember, 1);

        AuditVerdict verdict = AuditVerifier.Verify(_audit);

        Assert.That(verdict, Is.EqualTo(Unclaimed(new AuditVerdict(3, _tip, Break: null, Tear: null))));
    }

    /// <summary>An empty segment after a tear is torn too, and the next line must name both, oldest first.</summary>
    [Test]
    public void AnEmptySegmentAfterATear_IsNamedToo()
    {
        Append(November, 1);
        ChainTip whole = _tip;
        TornBytes first = Tear(November, """{"v":1""");
        TornBytes empty = Tear(SecondOfNovember, "");

        _tip = whole with { Torn = [first] };
        Append(ThirdOfNovember, 1);
        AuditVerdict oneNamed = AuditVerifier.Verify(_audit);

        File.Delete(Path.Combine(_folder, ThirdOfNovember));
        _tip = whole with { Torn = [first, empty] };
        Append(ThirdOfNovember, 1);
        AuditVerdict bothNamed = AuditVerifier.Verify(_audit);

        Assert.Multiple(() =>
        {
            Assert.That(oneNamed.Break,
                Is.EqualTo(new ChainBreak(ThirdOfNovember, 1, 2, ChainProblem.TornNotNamed, null)));
            Assert.That(bothNamed.IsIntact, Is.True);
        });
    }

    /// <summary>A tear named wrong breaks the chain at the line that names it.</summary>
    [Test]
    public void ATearNamedWrong_BreaksTheChainAtTheLineNamingIt()
    {
        Append(November, 1);
        TornBytes torn = Tear(November, """{"v":1""");
        _tip = _tip with { Torn = [torn with { Offset = torn.Offset + 1 }] };
        Append(SecondOfNovember, 1);

        Assert.That(AuditVerifier.Verify(_audit).Break,
            Is.EqualTo(new ChainBreak(SecondOfNovember, 1, 2, ChainProblem.TornNotNamed, null)));
    }

    /// <summary>A line naming torn bytes where nothing was torn breaks the chain at that line.</summary>
    [Test]
    public void ATearNamedWhereNothingIsTorn_BreaksTheChainThere()
    {
        Append(November, 1);
        _tip = _tip with { Torn = [TornBytes.Of(November, 0, "nothing"u8)] };
        Append(November, 1);

        Assert.That(AuditVerifier.Verify(_audit).Break,
            Is.EqualTo(new ChainBreak(November, 2, 2, ChainProblem.TornNotNamed, null)));
    }

    /// <summary>An empty last segment is the record's torn end, nothing at its start; the chain is intact.</summary>
    [Test]
    public void AnEmptyLastSegment_IsTheRecordsTornEnd()
    {
        Append(November, 2);
        Tear(SecondOfNovember, "");

        Assert.That(AuditVerifier.Verify(_audit),
            Is.EqualTo(Unclaimed(new AuditVerdict(2, _tip, null, new TornTail(SecondOfNovember, 1, 0, 0)))));
    }

    /// <summary>
    /// A record whose last whole lines were cut off reads as intact: the chain holds what is left, and nothing in it
    /// says how long it was. That is the verifier's limit, held here so no one believes otherwise.
    /// </summary>
    [Test]
    public void ARecordWithItsLastLinesCutOff_ReadsAsIntact()
    {
        Append(November, 4);

        Rewrite(November, lines => lines.RemoveRange(2, 2));
        AuditVerdict verdict = AuditVerifier.Verify(_audit);

        Assert.Multiple(() =>
        {
            Assert.That(verdict.IsIntact, Is.True);
            Assert.That(verdict.Lines, Is.EqualTo(2));
        });
    }

    /// <summary>A chain whose lines hold decisions among the calls is intact, each line counted.</summary>
    [Test]
    public void AChainWithDecisionLines_IsIntact()
    {
        Append(November, 1);
        AppendRecord(November, Refusal());
        Append(November, 1);

        AuditVerdict verdict = AuditVerifier.Verify(_audit);

        Assert.Multiple(() =>
        {
            Assert.That(verdict.Break, Is.Null);
            Assert.That((verdict.IsIntact, verdict.Lines), Is.EqualTo((true, 3L)));
        });
    }

    /// <summary>
    /// Every verdict, whole or broken, says what no verdict can prove: that the tail is all there, how durable the
    /// lines were beyond what their writer asserted, and what lines of an earlier format hold.
    /// </summary>
    [Test]
    public void EveryVerdict_SaysWhatItCannotProve()
    {
        Append(November, 2);
        AuditVerdict whole = AuditVerifier.Verify(_audit);

        Rewrite(November, lines => lines.RemoveAt(0));
        AuditVerdict broken = AuditVerifier.Verify(_audit);

        AuditLimit[] limits =
            [AuditLimit.TailNotProved, AuditLimit.DurabilityIsTheWriters, AuditLimit.EarlierFormatsNotRead];
        Assert.Multiple(() =>
        {
            Assert.That(whole.Limits, Is.EqualTo(limits));
            Assert.That(broken.IsIntact, Is.False);
            Assert.That(broken.Limits, Is.EqualTo(limits));
        });
    }

    /// <summary>Writes this many records on the chain into a month's file, as the store would.</summary>
    private void Append(string fileName, int count)
    {
        for (int written = 0; written < count; written++) AppendRecord(fileName, Record($"op-{_tip.NextSequence}"));
    }

    /// <summary>Writes one record on the chain into a month's file, as the store would.</summary>
    private void AppendRecord(string fileName, AuditEvent record)
    {
        AuditLine line = AuditEnvelope.Write(_tip, AuditJson.BytesOf(record));
        File.AppendAllBytes(Path.Combine(_folder, fileName), [.. line.Bytes, NewLine]);
        _tip = line.Tip;
    }

    /// <summary>
    /// Bytes a cut-off write leaves at a segment's end, the segment made if it isn't there, named as torn.
    /// </summary>
    private TornBytes Tear(string fileName, string text)
    {
        string file = Path.Combine(_folder, fileName);
        long offset = File.Exists(file) ? new FileInfo(file).Length : 0;
        File.AppendAllText(file, text);
        return TornBytes.Of(fileName, offset, Encoding.UTF8.GetBytes(text));
    }

    /// <summary>Changes a month's whole lines and writes them back, each ending in its newline.</summary>
    private void Rewrite(string fileName, Action<List<byte[]>> change)
    {
        List<byte[]> lines = Lines(fileName);
        change(lines);
        File.WriteAllBytes(Path.Combine(_folder, fileName), [.. lines.SelectMany(line => line.Append(NewLine))]);
    }

    /// <summary>A month's whole lines, without their newlines.</summary>
    private List<byte[]> Lines(string fileName)
    {
        byte[] bytes = File.ReadAllBytes(Path.Combine(_folder, fileName));
        List<byte[]> lines = [];
        for (int start = 0, end; start < bytes.Length; start = end + 1)
        {
            end = Array.IndexOf(bytes, NewLine, start);
            lines.Add(bytes[start..end]);
        }

        return lines;
    }

    /// <summary>The verdict with its lines, as the test writes them, under one writer that stated no claim.</summary>
    private static AuditVerdict Unclaimed(AuditVerdict verdict) =>
        verdict with { Writers = [new AuditVerdict.WriterLines("", Claim: null, verdict.Lines)] };

    /// <summary>A line read strictly, as the test wrote it.</summary>
    private static AuditLine Read(byte[] bytes) =>
        AuditEnvelope.TryRead(bytes, out AuditLine? line, out _) ? line : throw new AssertionException("unread");

    /// <summary>The line's text with one part replaced, its hash left as it was.</summary>
    private static byte[] Replaced(byte[] line, string from, string to) =>
        Encoding.UTF8.GetBytes(Encoding.UTF8.GetString(line).Replace(from, to, StringComparison.Ordinal));

    /// <summary>A call's end, the same for every record but its operation.</summary>
    private static AuditEvent.ToolCall Record(string operation) => new(operation, "call-1", "WriteFile",
        new AuditEffect(ReadOnly: false, Destructive: true, Idempotent: false, OpenWorld: false,
            Source: EffectSource.Declared), [], "5f1a0c3b9d2e4a68", AuditStage.Ended,
        AuditOutcome.Ran, "s-1", 1, "cli", AuditAttribution.Ungated,
        new DateTimeOffset(2026, 11, 30, 23, 0, 0, TimeSpan.Zero));

    /// <summary>The host's policy refusing a call, its one argument hashed.</summary>
    private static AuditEvent.Decision Refusal() => new("s-1", 1, "cli", "call-2", Request: null, "WriteFile",
        DecisionKind.Refused, FirstRequest: null, AuditAttribution.Ungated,
        [new AuditArgument("path", AuditValueKind.Text, Hash: new string('a', 64), Bytes: 8)], "5f1a0c3b9d2e4a68",
        new DateTimeOffset(2026, 11, 30, 23, 0, 1, TimeSpan.Zero));
}
