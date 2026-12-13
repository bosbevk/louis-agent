using System.Text;
using System.Text.Json;
using LouisAgent.Core.Audit.Integrity;
using LouisAgent.Core.Audit.Integrity.Reading;
using LouisAgent.Core.Audit.Records;
using LouisAgent.Core.Audit.Records.Attribution;

namespace LouisAgent.Core.Tests.Audit.Integrity;

/// <summary>
/// A line of the audit record is written once and read back from its exact bytes: its own hash shows any change
/// made after it was written, and a line that isn't a whole envelope in its fixed order is refused, naming why.
/// </summary>
public class AuditEnvelopeTests
{
    private static readonly string Zeros = new('0', 64);

    private static readonly AuditEvent.ToolCall Push = new("op-1", "call-1", "GitPush",
        new AuditEffect(ReadOnly: false, Destructive: true, Idempotent: false, OpenWorld: true,
            Source: EffectSource.Declared), [], "5f1a0c3b9d2e4a68", AuditStage.Started,
        Outcome: null, "s-1", 2, "api", AuditAttribution.Ungated,
        new DateTimeOffset(2026, 12, 7, 10, 0, 0, TimeSpan.Zero))
    {
        Writer = "w-7c2e",
    };

    /// <summary>The line's bytes are the contract, so they are pinned, and its hash covers all but itself.</summary>
    [Test]
    public void AWrittenLine_IsPinned()
    {
        // One line in the file: the raw text's line breaks are only there to keep it readable.
        string covered = $$$"""
                            {"v":1,"seq":1,"prev":"{{{Zeros}}}","record":{"kind":"call","schema":2,"operation":"op-1",
                            "call":"call-1","tool":"GitPush",
                            "effect":{"readOnly":false,"destructive":true,"idempotent":false,"openWorld":true,
                            "source":"declared"},
                            "arguments":[],"hashKeyId":"5f1a0c3b9d2e4a68","stage":"started",
                            "outcome":null,"session":"s-1","turn":2,"host":"api",
                            "attribution":{"agent":null,"principal":{"kind":"unattributed","id":null},
                            "authority":{"kind":"ungated","policy":null,"request":null}},
                            "at":"2026-12-07T10:00:00+00:00","writer":"w-7c2e"}
                            """.ReplaceLineEndings("");

        AuditLine line = LineOf(ChainTip.Start, Push);

        Assert.That(Text(line.Bytes), Is.EqualTo(Sealed(covered)));
    }

    /// <summary>
    /// A line after torn bytes names them between its previous hash and its record, each by file, offset, length and
    /// hash, and its own hash covers them, so they are pinned with the line.
    /// </summary>
    [Test]
    public void ALineAfterTornBytes_NamesThem_AndIsPinned()
    {
        ChainTip after = ChainTip.Start with { Torn = [new TornBytes("audit-2026-11.jsonl", 120, 5, Zeros)] };
        string covered = $$$"""
                            {"v":1,"seq":1,"prev":"{{{Zeros}}}",
                            "torn":[{"file":"audit-2026-11.jsonl","offset":120,"length":5,"hash":"{{{Zeros}}}"}],
                            "record":{"kind":"call","schema":2,"operation":"op-1","call":"call-1","tool":"GitPush",
                            "effect":{"readOnly":false,"destructive":true,"idempotent":false,"openWorld":true,
                            "source":"declared"},
                            "arguments":[],"hashKeyId":"5f1a0c3b9d2e4a68","stage":"started",
                            "outcome":null,"session":"s-1","turn":2,"host":"api",
                            "attribution":{"agent":null,"principal":{"kind":"unattributed","id":null},
                            "authority":{"kind":"ungated","policy":null,"request":null}},
                            "at":"2026-12-07T10:00:00+00:00","writer":"w-7c2e"}
                            """.ReplaceLineEndings("");

        Assert.That(Text(LineOf(after, Push).Bytes), Is.EqualTo(Sealed(covered)));
    }

    /// <summary>The torn bytes a line names read back as written, and the chain's end after it names none.</summary>
    [Test]
    public void TheTornBytesALineNames_ReadBack()
    {
        TornBytes[] torn = [new("audit-2026-11.jsonl", 120, 5, Zeros), new("audit-2026-11.2.jsonl", 0, 0, Zeros)];
        AuditLine written = LineOf(ChainTip.Start with { Torn = torn }, Push);

        bool holds = AuditEnvelope.TryRead(written.Bytes, out AuditLine? read, out EnvelopeProblem? problem);

        Assert.Multiple(() =>
        {
            Assert.That(holds, Is.True, $"refused: {problem}");
            Assert.That(read!.Envelope, Is.EqualTo(written.Envelope));
            Assert.That(read.Envelope.Torn, Is.EqualTo(torn));
            Assert.That(read.Tip.Torn, Is.Empty);
        });
    }

    /// <summary>
    /// A torn field the writer would never write is refused: it is a list of at least one, each a file, an offset, a
    /// length and a hash, in that order and no more.
    /// </summary>
    [TestCase("[]")]
    [TestCase("{}")]
    [TestCase("[1]")]
    [TestCase("""[{"file":"a","offset":1,"length":1}]""")]
    [TestCase("""[{"offset":1,"file":"a","length":1,"hash":"#"}]""")]
    [TestCase("""[{"file":"a","offset":-1,"length":1,"hash":"#"}]""")]
    [TestCase("""[{"file":"a","offset":1,"length":1.5,"hash":"#"}]""")]
    [TestCase("""[{"file":"a","offset":1,"length":1,"hash":"not a hash"}]""")]
    [TestCase("""[{"file":"a","offset":1,"length":1,"hash":"#","more":1}]""")]
    [TestCase("""[{"file":"","offset":1,"length":1,"hash":"#"}]""")]
    [TestCase("[{\"file\":\"\\u0061\",\"offset\":1,\"length\":1,\"hash\":\"#\"}]")]
    public void ATornFieldOutOfShape_IsRefused(string torn)
    {
        string covered = $$"""{"v":1,"seq":1,"prev":"{{Zeros}}","torn":{{torn.Replace("#", Zeros)}},"record":{}""";

        Assert.That(Problem(Sealed(covered)), Is.EqualTo(EnvelopeProblem.TornOutOfShape));
    }

    /// <summary>A line reads back as written: its envelope, its record's bytes, and where the chain now ends.</summary>
    [Test]
    public void AWrittenLine_ReadsBack()
    {
        AuditLine written = LineOf(ChainTip.Start, Push);

        bool holds = AuditEnvelope.TryRead(written.Bytes, out AuditLine? read, out EnvelopeProblem? problem);

        Assert.Multiple(() =>
        {
            Assert.That(holds, Is.True, $"refused: {problem}");
            Assert.That(read!.Envelope, Is.EqualTo(written.Envelope));
            Assert.That(read.RecordBytes.ToArray(), Is.EqualTo(written.RecordBytes.ToArray()));
            Assert.That(read.Tip, Is.EqualTo(new ChainTip(1, written.Envelope.Hash)));
            Assert.That(JsonSerializer.Deserialize<AuditEvent>(read.RecordBytes, AuditJson.Options), Is.EqualTo(Push));
        });
    }

    /// <summary>The next line carries the chain on: one more in sequence, and the hash of the line before.</summary>
    [Test]
    public void TheNextLine_CarriesTheChainOn()
    {
        AuditLine first = LineOf(ChainTip.Start, Push);

        AuditLine second = LineOf(first.Tip, Push with
        {
            Stage = AuditStage.Ended,
            Outcome = AuditOutcome.Ran
        });

        Assert.Multiple(() =>
        {
            Assert.That(first.Envelope.Previous, Is.EqualTo(Zeros));
            Assert.That(second.Envelope.Sequence, Is.EqualTo(2));
            Assert.That(second.Envelope.Previous, Is.EqualTo(first.Envelope.Hash));
            Assert.That(second.Envelope.Hash, Is.Not.EqualTo(first.Envelope.Hash));
        });
    }

    /// <summary>A field changed after the line was written, its hash left as it was, is caught by that hash.</summary>
    [TestCase("\"seq\":1,", "\"seq\":2,", EnvelopeProblem.HashMismatch)]
    [TestCase("\"prev\":\"0", "\"prev\":\"1", EnvelopeProblem.HashMismatch)]
    [TestCase("\"GitPush\"", "\"GitPusH\"", EnvelopeProblem.HashMismatch)]
    [TestCase("\"outcome\":null", "\"outcome\":\"ran\"", EnvelopeProblem.HashMismatch)]
    [TestCase("\"v\":1,", "\"v\":2,", EnvelopeProblem.UnknownVersion)]
    public void AFieldChangedAfterwards_IsRefused(string was, string becomes, EnvelopeProblem why) =>
        Assert.That(Problem(Written().Replace(was, becomes)), Is.EqualTo(why));

    /// <summary>The hash itself changed is caught too, since it no longer matches the bytes it covers.</summary>
    [Test]
    public void TheHashChangedAfterwards_IsRefused()
    {
        const string hashField = "\"hash\":\"";
        string line = Written();
        int at = line.IndexOf(hashField, StringComparison.Ordinal) + hashField.Length;
        string changed = $"{line[..at]}{(line[at] == 'a' ? 'b' : 'a')}{line[(at + 1)..]}";

        Assert.That(Problem(changed), Is.EqualTo(EnvelopeProblem.HashMismatch));
    }

    /// <summary>A line that isn't JSON, or isn't an object, is refused, naming why.</summary>
    [TestCase("{not json", EnvelopeProblem.NotJson)]
    [TestCase("[1]", EnvelopeProblem.WrongType)]
    public void ALineThatIsNoEnvelope_IsRefused(string line, EnvelopeProblem why) =>
        Assert.That(Problem(line), Is.EqualTo(why));

    /// <summary>Each way a written line can be bent out of its shape is refused, with its own reason.</summary>
    [TestCase("\"v\":1,", "\"v\":1,\"v\":1,", EnvelopeProblem.DuplicateField)]
    [TestCase("{\"v\":1,\"seq\":1,", "{\"seq\":1,\"v\":1,", EnvelopeProblem.FieldOutOfOrder)]
    [TestCase("\"v\":1,", "\"v\":1,\"extra\":1,", EnvelopeProblem.UnexpectedField)]
    [TestCase("\"v\":1,", "\"\\u0076\":1,", EnvelopeProblem.UnexpectedField)]
    [TestCase("\"seq\":1,", "\"seq\":\"1\",", EnvelopeProblem.WrongType)]
    [TestCase("\"v\":1,", "\"v\":1.0,", EnvelopeProblem.WrongType)]
    public void AWrittenLineBentOutOfShape_IsRefused(string was, string becomes, EnvelopeProblem why) =>
        Assert.That(Problem(Written().Replace(was, becomes)), Is.EqualTo(why));

    /// <summary>A line that stops before its hash, or goes on after it, is refused.</summary>
    [Test]
    public void ALineMissingAFieldOrWithAFieldTooMany_IsRefused()
    {
        string line = Written();
        string unsealed = $"{line[..line.IndexOf(",\"hash\":", StringComparison.Ordinal)]}}}";
        string extra = $$"""{{line[..^1]}},"extra":1}""";
        string twice = $$"""{{line[..^1]}},"hash":"{{Zeros}}"}""";

        Assert.Multiple(() =>
        {
            Assert.That(Problem(unsealed), Is.EqualTo(EnvelopeProblem.MissingField));
            Assert.That(Problem(extra), Is.EqualTo(EnvelopeProblem.UnexpectedField));
            Assert.That(Problem(twice), Is.EqualTo(EnvelopeProblem.DuplicateField));
        });
    }

    /// <summary>Bytes before or after the envelope are refused, a space included.</summary>
    [TestCase(" ", "")]
    [TestCase("", " ")]
    [TestCase("", "x")]
    [TestCase("", "{}")]
    public void StrayBytes_AreRefused(string before, string after) =>
        Assert.That(Problem($"{before}{Written()}{after}"), Is.EqualTo(EnvelopeProblem.StrayBytes));

    /// <summary>A record that isn't an object, or a hash that isn't written as one, is refused.</summary>
    [Test]
    public void ARecordOrAHashOfTheWrongShape_IsRefused()
    {
        string notAnObject = $$"""{"v":1,"seq":1,"prev":"{{Zeros}}","record":[1]""";
        const string shortPrevious = """{"v":1,"seq":1,"prev":"abc","record":{}""";

        Assert.Multiple(() =>
        {
            Assert.That(Problem(Sealed(notAnObject)), Is.EqualTo(EnvelopeProblem.WrongType));
            Assert.That(Problem(Sealed(shortPrevious)), Is.EqualTo(EnvelopeProblem.NotAHash));
        });
    }

    /// <summary>Escapes, other scripts and emoji in a record go through unchanged, and the line still holds.</summary>
    [Test]
    public void EscapesAndUnicode_HoldThroughTheLine()
    {
        AuditEvent.ToolCall odd = Push with
        {
            Tool = "Wörk \"quoted\"\ttab\u2028",
            Session = "s-ünï-😀"
        };

        AuditLine written = LineOf(ChainTip.Start, odd);
        bool holds = AuditEnvelope.TryRead(written.Bytes, out AuditLine? read, out _);

        Assert.Multiple(() =>
        {
            Assert.That(holds, Is.True);
            Assert.That(JsonSerializer.Deserialize<AuditEvent>(read!.RecordBytes, AuditJson.Options), Is.EqualTo(odd));
        });
    }

    /// <summary>
    /// A record with fields this code doesn't know, as a newer writer's would be, still holds: the hash is over the
    /// bytes as written, never over what this code would write.
    /// </summary>
    [Test]
    public void ARecordWithNewerFields_StillHolds()
    {
        string covered = $$$"""
                            {"v":1,"seq":1,"prev":"{{{Zeros}}}",
                            "record":{"tool":"GitPush","newer":{"list":[1,2.5,null],"text":"é é"}}
                            """.ReplaceLineEndings("");

        Assert.That(Problem(Sealed(covered)), Is.Null);
    }

    /// <summary>A line as the writer makes it, as text.</summary>
    private static string Written() => Text(LineOf(ChainTip.Start, Push).Bytes);

    /// <summary>The line after this end holding this record, written as the sink writes it.</summary>
    private static AuditLine LineOf(ChainTip after, AuditEvent record) =>
        AuditEnvelope.Write(after, AuditJson.BytesOf(record));

    /// <summary>A line of these covered bytes, sealed with their own hash as a writer of any version would.</summary>
    private static string Sealed(string covered) =>
        $$"""{{covered}},"hash":"{{ChainHash.Of(ChainHashTests.Utf8(covered))}}"}""";

    /// <summary>Why the reader refuses the line, or null when it holds.</summary>
    private static EnvelopeProblem? Problem(string line)
    {
        AuditEnvelope.TryRead(ChainHashTests.Utf8(line), out _, out EnvelopeProblem? problem);
        return problem;
    }

    /// <summary>The bytes of a line, as text.</summary>
    private static string Text(byte[] bytes) => Encoding.UTF8.GetString(bytes);
}
