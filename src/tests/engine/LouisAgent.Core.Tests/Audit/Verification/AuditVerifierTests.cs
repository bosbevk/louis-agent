using System.Text;
using LouisAgent.Core.Audit.Integrity;
using LouisAgent.Core.Audit.Integrity.Reading;
using LouisAgent.Core.Audit.Records;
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
    private const byte NewLine = (byte)'\n';

    private string _folder = "";
    private ChainTip _tip = ChainTip.Start;

    /// <summary>An empty audit folder of the test's own, and a chain not yet begun.</summary>
    [SetUp]
    public void MakeTheFolder()
    {
        _folder = Directory.CreateTempSubdirectory("audit-verify-").FullName;
        _tip = ChainTip.Start;
    }

    /// <summary>Takes the folder away again.</summary>
    [TearDown]
    public void RemoveTheFolder() => Directory.Delete(_folder, recursive: true);

    /// <summary>A record no one touched is intact across its months, and ends where its writer left it.</summary>
    [Test]
    public void AnUntouchedRecord_AcrossMonths_IsIntact()
    {
        Append(November, 3);
        Append(December, 2);

        AuditVerdict verdict = AuditVerifier.Verify(_folder);

        Assert.That(verdict, Is.EqualTo(new AuditVerdict(5, _tip, Break: null, Tear: null)));
        Assert.That(verdict.IsIntact, Is.True);
    }

    /// <summary>A folder with no record yet is intact, and its chain hasn't begun.</summary>
    [Test]
    public void AnEmptyFolder_IsIntact_AtTheStart() =>
        Assert.That(AuditVerifier.Verify(_folder), Is.EqualTo(new AuditVerdict(0, ChainTip.Start, null, null)));

    /// <summary>A record changed with its hash left as it was is named at its own line, by its own hash.</summary>
    [Test]
    public void ALineChanged_ButNotItsHash_IsNamedAtThatLine()
    {
        Append(November, 3);

        Rewrite(November, lines => lines[1] = Replaced(lines[1], "op-2", "op-X"));
        AuditVerdict verdict = AuditVerifier.Verify(_folder);

        Assert.That(verdict.Break,
            Is.EqualTo(new ChainBreak(November, 2, 2, ChainProblem.LineUnreadable, EnvelopeProblem.HashMismatch)));
        Assert.That(verdict.Lines, Is.EqualTo(1));
    }

    /// <summary>A line written again with its hash computed again holds alone, so the line after it names it.</summary>
    [Test]
    public void ALineWrittenAgain_WithANewHash_BreaksTheChainAtTheLineAfter()
    {
        Append(November, 3);
        AuditLine first = Lines(November).Select(Read).First();

        AuditLine forged = AuditEnvelope.Write(first.Tip, Record("op-X"));
        Rewrite(November, lines => lines[1] = forged.Bytes);

        Assert.That(AuditVerifier.Verify(_folder).Break,
            Is.EqualTo(new ChainBreak(November, 3, 3, ChainProblem.PreviousNotTheLineBefore, null)));
    }

    /// <summary>Two lines swapped are named where the order first goes wrong.</summary>
    [Test]
    public void TwoLinesSwapped_AreNamedAtTheFirst()
    {
        Append(November, 3);

        Rewrite(November, lines => (lines[1], lines[2]) = (lines[2], lines[1]));

        Assert.That(AuditVerifier.Verify(_folder).Break,
            Is.EqualTo(new ChainBreak(November, 2, 2, ChainProblem.SequenceNotNext, null)));
    }

    /// <summary>A line taken out of the middle is missed at its place, though the lines after it are whole.</summary>
    [Test]
    public void ALineTakenOutOfTheMiddle_IsMissedAtItsPlace()
    {
        Append(November, 2);
        Append(December, 2);

        Rewrite(December, lines => lines.RemoveAt(0));

        Assert.That(AuditVerifier.Verify(_folder).Break,
            Is.EqualTo(new ChainBreak(December, 1, 3, ChainProblem.SequenceNotNext, null)));
    }

    /// <summary>A line with a field twice is refused, whatever its hash says.</summary>
    [Test]
    public void ALineWithAFieldTwice_IsRefused()
    {
        Append(November, 2);

        Rewrite(November, lines => lines[1] = Replaced(lines[1], """{"v":1,""", """{"v":1,"v":1,"""));

        Assert.That(AuditVerifier.Verify(_folder).Break,
            Is.EqualTo(new ChainBreak(November, 2, 2, ChainProblem.LineUnreadable, EnvelopeProblem.DuplicateField)));
    }

    /// <summary>A line with bytes after its envelope's end is refused, whatever its hash says.</summary>
    [Test]
    public void ALineWithBytesAfterItsEnd_IsRefused()
    {
        Append(November, 2);

        Rewrite(November, lines => lines[1] = [.. lines[1], .. " {}"u8]);

        Assert.That(AuditVerifier.Verify(_folder).Break,
            Is.EqualTo(new ChainBreak(November, 2, 2, ChainProblem.LineUnreadable, EnvelopeProblem.StrayBytes)));
    }

    /// <summary>A last line with no end is torn, as a cut-off write leaves it, and what is before is intact.</summary>
    [Test]
    public void ATornLastLine_IsTorn_NotAnEdit()
    {
        Append(November, 2);
        long whole = new FileInfo(Path.Combine(_folder, November)).Length;

        File.AppendAllText(Path.Combine(_folder, November), """{"v":1,"se""");
        AuditVerdict verdict = AuditVerifier.Verify(_folder);

        Assert.That(verdict, Is.EqualTo(new AuditVerdict(2, _tip, null, new TornTail(November, 3, whole, 10))));
        Assert.That(verdict.IsIntact, Is.True);
    }

    /// <summary>A torn line with another month after it breaks the chain: only the record's end may be torn.</summary>
    [Test]
    public void ATornLine_WithAnotherMonthAfterIt_BreaksTheChain()
    {
        Append(November, 2);
        File.AppendAllText(Path.Combine(_folder, November), """{"v":1,"se""");
        Append(December, 1);

        Assert.That(AuditVerifier.Verify(_folder).Break,
            Is.EqualTo(new ChainBreak(November, 3, 3, ChainProblem.TornInside, null)));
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
        AuditVerdict verdict = AuditVerifier.Verify(_folder);

        Assert.That(verdict.IsIntact, Is.True);
        Assert.That(verdict.Lines, Is.EqualTo(2));
    }

    /// <summary>
    /// Every verdict, whole or broken, says what no verdict can prove: that the tail is all there, and how durable
    /// the writer's lines were, which the folder doesn't record.
    /// </summary>
    [Test]
    public void EveryVerdict_SaysWhatItCannotProve()
    {
        Append(November, 2);
        AuditVerdict whole = AuditVerifier.Verify(_folder);

        Rewrite(November, lines => lines.RemoveAt(0));
        AuditVerdict broken = AuditVerifier.Verify(_folder);

        AuditLimit[] limits = [AuditLimit.TailNotProved, AuditLimit.DurabilityIsTheWriters];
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
        for (int written = 0; written < count; written++)
        {
            AuditLine line = AuditEnvelope.Write(_tip, Record($"op-{_tip.NextSequence}"));
            File.AppendAllBytes(Path.Combine(_folder, fileName), [.. line.Bytes, NewLine]);
            _tip = line.Tip;
        }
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

    /// <summary>A line read strictly, as the test wrote it.</summary>
    private static AuditLine Read(byte[] bytes) =>
        AuditEnvelope.TryRead(bytes, out AuditLine? line, out _) ? line : throw new AssertionException("unread");

    /// <summary>The line's text with one part replaced, its hash left as it was.</summary>
    private static byte[] Replaced(byte[] line, string from, string to) =>
        Encoding.UTF8.GetBytes(Encoding.UTF8.GetString(line).Replace(from, to, StringComparison.Ordinal));

    /// <summary>A call's end, the same for every record but its operation.</summary>
    private static AuditEvent Record(string operation) => new(operation, "call-1", "WriteFile",
        new AuditEffect(ReadOnly: false, Destructive: true, Idempotent: false, OpenWorld: false), AuditStage.Ended,
        AuditOutcome.Ran, "s-1", 1, "cli", new DateTimeOffset(2026, 11, 30, 23, 0, 0, TimeSpan.Zero));
}
