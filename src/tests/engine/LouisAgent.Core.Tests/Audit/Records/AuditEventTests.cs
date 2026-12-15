using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using LouisAgent.Abstractions.Sessions;
using LouisAgent.Core.Audit.Integrity.Reading;
using LouisAgent.Core.Audit.Platform;
using LouisAgent.Core.Audit.Records;
using LouisAgent.Core.Audit.Records.Attribution;
using LouisAgent.Core.Audit.Records.Decisions;
using LouisAgent.Core.Config.Choices;

namespace LouisAgent.Core.Tests.Audit.Records;

/// <summary>
/// An audit record's JSON: its kind first, then its schema, camelCase names, enums by name, and the recording only on
/// a call that was played back. A line that isn't exactly one kind this build reads is refused, whatever is wrong.
/// </summary>
public class AuditEventTests
{
    /// <summary>The agent that ran the call, for the shared key its host named, under the host's policy.</summary>
    private static readonly AuditAttribution UnderPolicy = new("coding",
        new AuditPrincipal(PrincipalKind.SharedKey, "operator"), AuditAuthority.OfPolicy("AskBeforeDestructive"));

    private static readonly AuditEvent.ToolCall Ended = new("op-1", null, "ReadFile",
        new AuditEffect(ReadOnly: true, Destructive: false, Idempotent: true, OpenWorld: false,
            Source: EffectSource.Declared), [], "5f1a0c3b9d2e4a68", AuditStage.Ended,
        AuditOutcome.PlayedBack, null, null, "mcp", UnderPolicy,
        new DateTimeOffset(2026, 12, 7, 10, 0, 0, TimeSpan.Zero))
    {
        Writer = "w-1",
    };

    /// <summary>The policy's refusal of a push, its tool named readable.</summary>
    private static readonly AuditEvent.Decision Refusal = new("s-1", 1, "cli", "c1", Request: null, "GitPush",
        DecisionKind.Refused, FirstRequest: null, UnderPolicy, [], "5f1a0c3b9d2e4a68", Ended.At)
    {
        Writer = "w-1",
    };

    /// <summary>A name kept only as its keyed hash, which is written as the chain's hashes are.</summary>
    private static readonly string HashedName = Convert.ToHexStringLower(SHA256.HashData("GitPush"u8));

    // One line: the raw text's line breaks are only there to keep it readable.
    private static readonly string Pinned = """
                                            {"kind":"call","schema":2,"operation":"op-1","call":null,"tool":"ReadFile",
                                            "effect":{"readOnly":true,"destructive":false,"idempotent":true,
                                            "openWorld":false,"source":"declared"},
                                            "arguments":[],"hashKeyId":"5f1a0c3b9d2e4a68","stage":"ended",
                                            "outcome":"playedBack","session":null,"turn":null,"host":"mcp",
                                            "attribution":{"agent":"coding",
                                            "principal":{"kind":"sharedKey","id":"operator"},
                                            "authority":{"kind":"policy",
                                            "policy":"AskBeforeDestructive","request":null}},
                                            "at":"2026-12-07T10:00:00+00:00","writer":"w-1"}
                                            """.ReplaceLineEndings("");

    /// <summary>A file store's claim on Linux, of a folder read as ext4.</summary>
    private static readonly AuditEvent.WriterClaim FileClaim = AuditEvent.WriterClaim.Of(Ended.At, OsFamily.Linux,
        AuditStoreKind.File, "ext4", AuditGuarantee.Full);

    private static readonly string PinnedClaim = """
                                                 {"kind":"writer","schema":2,"at":"2026-12-07T10:00:00+00:00",
                                                 "os":"linux","store":"file","fileSystem":"ext4",
                                                 "dataAcknowledged":true,"reachesPersistentMedia":true,
                                                 "newNamesDurable":true,"writer":"w-1"}
                                                 """.ReplaceLineEndings("");

    /// <summary>The record's JSON is pinned, since a line's hash covers it exactly as written.</summary>
    [Test]
    public void ARecord_IsWrittenAsPinned_ItsKindAndSchemaFirst()
    {
        Assert.That(Encoding.UTF8.GetString(AuditJson.BytesOf(Ended)), Is.EqualTo(Pinned));
    }

    /// <summary>A pinned line reads back as the kind it was written as.</summary>
    [Test]
    public void APinnedLine_ReadsBackAsItsKind()
    {
        Assert.That(JsonSerializer.Deserialize<AuditEvent>(Pinned, AuditJson.Options), Is.EqualTo(Ended));
    }

    /// <summary>A writer's claim names the store it keeps its record in, right after the system it ran on.</summary>
    [Test]
    public void AClaim_IsWrittenNamingItsStore_AndReadsBackAsItWas()
    {
        AuditEvent.WriterClaim claim = FileClaim with { Writer = "w-1" };

        string json = Encoding.UTF8.GetString(AuditJson.BytesOf(claim));

        Assert.Multiple(() =>
        {
            Assert.That(json, Is.EqualTo(PinnedClaim));
            Assert.That(JsonSerializer.Deserialize<AuditEvent>(json, AuditJson.Options), Is.EqualTo(claim));
        });
    }

    /// <summary>A claim made on this system names the family of system this process runs on.</summary>
    [Test]
    public void AClaimOnThisSystem_NamesItsFamily()
    {
        Assume.That(OperatingSystem.IsWindows() || OperatingSystem.IsLinux(), "the tests run on Windows and Linux");
        OsFamily expected = OperatingSystem.IsWindows() ? OsFamily.Windows : OsFamily.Linux;

        var claim = AuditEvent.WriterClaim.Of(Ended.At, AuditStoreKind.Mongo, null, AuditGuarantee.Acknowledged);

        Assert.That(claim.Os, Is.EqualTo(expected));
    }

    /// <summary>A claim that doesn't name its store doesn't read.</summary>
    [Test]
    public void AClaimWithoutItsStore_IsRefused() =>
        Assert.That(() => JsonSerializer.Deserialize<AuditEvent>(PinnedClaim.Replace("\"store\":\"file\",", ""),
                AuditJson.Options),
            Throws.InstanceOf<JsonException>().With.Message.Contains("store"));

    /// <summary>A claim written in the schema before the store existed doesn't read, even naming its store.</summary>
    [Test]
    public void AClaimInTheSchemaBeforeTheStore_IsRefused() =>
        Assert.That(() => JsonSerializer.Deserialize<AuditEvent>(PinnedClaim.Replace("\"schema\":2", "\"schema\":1"),
                AuditJson.Options),
            Throws.InstanceOf<JsonException>().With.Message.Contains("schema 1"));

    /// <summary>The recording is written only when there is one, and read back as it was.</summary>
    [Test]
    public void TheRecording_IsWrittenOnlyWhenThereIsOne()
    {
        AuditEvent.ToolCall replayed = Ended with { Recording = "trial-9" };

        string json = Encoding.UTF8.GetString(AuditJson.BytesOf(replayed));

        Assert.Multiple(() =>
        {
            Assert.That(json, Does.EndWith(",\"recording\":\"trial-9\",\"writer\":\"w-1\"}"));
            Assert.That(JsonSerializer.Deserialize<AuditEvent>(json, AuditJson.Options), Is.EqualTo(replayed));
        });
    }

    /// <summary>
    /// A line that isn't one kind this build reads, in this one shape, is refused, naming what's wrong.
    /// </summary>
    [TestCaseSource(nameof(Refused))]
    public void ALineNotOfAKnownShape_IsRefused_SayingWhy(string json, string reason)
    {
        Assert.That(() => JsonSerializer.Deserialize<AuditEvent>(json, AuditJson.Options),
            Throws.InstanceOf<JsonException>().Or.InstanceOf<NotSupportedException>()
                .With.Message.Contains(reason));
    }

    /// <summary>Each way a line can differ from the one shape, and the word its refusal names it by.</summary>
    private static IEnumerable<TestCaseData> Refused()
    {
        yield return Case("an unknown kind", Pinned.Replace("\"kind\":\"call\"", "\"kind\":\"claim\""), "claim");
        yield return Case("no kind", Pinned.Replace("\"kind\":\"call\",", ""), "type discriminator");
        yield return Case("the kind not first",
            Pinned.Replace("\"kind\":\"call\",\"schema\":2,", "\"schema\":2,\"kind\":\"call\","), "type discriminator");
        yield return Case("schema 1", Pinned.Replace("\"schema\":2", "\"schema\":1"), "schema 1");
        yield return Case("no schema", Pinned.Replace("\"schema\":2,", ""), "schema");
        int attribution = Pinned.IndexOf(",\"attribution\"", StringComparison.Ordinal);
        int at = Pinned.IndexOf(",\"at\"", StringComparison.Ordinal);
        yield return Case("no attribution", Pinned.Remove(attribution, at - attribution), "attribution");
        yield return Case("no writer", Pinned.Replace(",\"writer\":\"w-1\"", ""), "writer");
        yield return Case("an extra field", Pinned.Replace("\"writer\"", "\"extra\":1,\"writer\""), "extra");
    }

    /// <summary>A decision naming its tool once, readable or as a keyed hash, reads back as it was written.</summary>
    [TestCaseSource(nameof(NamedOnce))]
    public void ADecisionNamingItsToolOnce_ReadsBack(AuditEvent.Decision written)
    {
        bool read = AuditEventReader.TryRead(AuditJson.BytesOf(written), out AuditEvent? back, out string? reason);

        Assert.That((read, back, reason), Is.EqualTo((true, (AuditEvent)written, (string?)null)));
    }

    /// <summary>
    /// A decision naming its tool both readable and hashed, by neither, empty, or by a hash that isn't one, is refused
    /// by the one reader, saying the tool must be named once.
    /// </summary>
    [TestCaseSource(nameof(NotNamedOnce))]
    public void ADecisionNotNamingItsToolOnce_IsRefused_SayingWhy(AuditEvent.Decision written)
    {
        bool read = AuditEventReader.TryRead(AuditJson.BytesOf(written), out _, out string? reason);

        Assert.Multiple(() =>
        {
            Assert.That(read, Is.False, "a decision not naming its tool once was read");
            Assert.That(reason, Does.Contain("must name its tool once"));
        });
    }

    /// <summary>A decision's tool named readable, and named only by its keyed hash.</summary>
    private static IEnumerable<TestCaseData> NamedOnce()
    {
        yield return new TestCaseData(Refusal).SetArgDisplayNames("readable");
        yield return new TestCaseData(Refusal with { Tool = null, ToolHash = HashedName })
            .SetArgDisplayNames("hashed");
    }

    /// <summary>Each way a decision can fail to name its tool once.</summary>
    private static IEnumerable<TestCaseData> NotNamedOnce()
    {
        yield return new TestCaseData(Refusal with { ToolHash = HashedName }).SetArgDisplayNames("both");
        yield return new TestCaseData(Refusal with { Tool = null }).SetArgDisplayNames("neither");
        yield return new TestCaseData(Refusal with { Tool = "" }).SetArgDisplayNames("an empty name");
        yield return new TestCaseData(Refusal with { Tool = null, ToolHash = "GitPush" })
            .SetArgDisplayNames("a hash that isn't one");
    }

    /// <summary>
    /// An approval or a rejection saying when the person answered, and any other decision saying nothing of it, reads
    /// back as it was written.
    /// </summary>
    [TestCaseSource(nameof(AnswerTimeInPlace))]
    public void AnAnswerTimeInItsPlace_ReadsBack(AuditEvent.Decision written)
    {
        bool read = AuditEventReader.TryRead(AuditJson.BytesOf(written), out AuditEvent? back, out string? reason);

        Assert.That((read, back, reason), Is.EqualTo((true, (AuditEvent)written, (string?)null)));
    }

    /// <summary>
    /// An approval or a rejection that doesn't say when the person answered, or any other decision that does, is
    /// refused by the one reader, saying which decisions carry it.
    /// </summary>
    [TestCaseSource(nameof(AnswerTimeOutOfPlace))]
    public void AnAnswerTimeOutOfPlace_IsRefused_SayingWhy(AuditEvent.Decision written)
    {
        bool read = AuditEventReader.TryRead(AuditJson.BytesOf(written), out _, out string? reason);

        Assert.Multiple(() =>
        {
            Assert.That(read, Is.False, "a decision with its answer's time out of place was read");
            Assert.That(reason, Does.Contain("only an approval or a rejection carries when the person answered"));
        });
    }

    /// <summary>
    /// A remembered approval that names no first request, or any other decision that names one, is refused by the one
    /// reader, naming the call and which decision carries it.
    /// </summary>
    [TestCaseSource(nameof(FirstRequestOutOfPlace))]
    public void AFirstRequestOutOfPlace_IsRefused_SayingWhy(AuditEvent.Decision written)
    {
        bool read = AuditEventReader.TryRead(AuditJson.BytesOf(written), out _, out string? reason);

        Assert.Multiple(() =>
        {
            Assert.That(read, Is.False, "a decision with its first request out of place was read");
            Assert.That(reason, Does.Contain("call 'c1' has firstRequest out of place"));
            Assert.That(reason, Does.Contain("only a remembered approval names the first request"));
        });
    }

    /// <summary>A remembered approval without its first request, and each other decision with one.</summary>
    private static IEnumerable<TestCaseData> FirstRequestOutOfPlace() =>
        Enum.GetValues<DecisionKind>().Select(decided =>
        {
            bool named = decided != DecisionKind.Remembered;
            string shown = named ? "naming one" : "naming none";
            return new TestCaseData(Line(decided, Answers.Contains(decided), named))
                .SetArgDisplayNames($"{decided}, {shown}");
        });

    /// <summary>The decisions that are a person's answer to a request, each of which says when they answered.</summary>
    private static readonly DecisionKind[] Answers =
        [DecisionKind.Approved, DecisionKind.ApprovedForThisChat, DecisionKind.Rejected];

    /// <summary>Each answer with its time, and each other decision without one.</summary>
    private static IEnumerable<TestCaseData> AnswerTimeInPlace() =>
        Enum.GetValues<DecisionKind>().Select(decided => Timed(decided, Answers.Contains(decided)));

    /// <summary>Each answer without its time, and each other decision with one.</summary>
    private static IEnumerable<TestCaseData> AnswerTimeOutOfPlace() =>
        Enum.GetValues<DecisionKind>().Select(decided => Timed(decided, !Answers.Contains(decided)));

    /// <summary>
    /// A decision of this kind, saying when the person answered or saying nothing of it, a remembered one naming the
    /// first request it stands on.
    /// </summary>
    private static TestCaseData Timed(DecisionKind decided, bool timed)
    {
        string shown = timed ? "with its time" : "without one";
        return new TestCaseData(Line(decided, timed, decided == DecisionKind.Remembered))
            .SetArgDisplayNames($"{decided}, {shown}");
    }

    /// <summary>
    /// A decision of this kind, saying when the person answered or not, and naming a first request or not.
    /// </summary>
    private static AuditEvent.Decision Line(DecisionKind decided, bool timed, bool namesFirst) =>
        Refusal with
        {
            Decided = decided,
            AnsweredAt = timed ? Ended.At : null,
            FirstRequest = namesFirst ? "ficc_c0" : null
        };

    private static TestCaseData Case(string name, string json, string reason) =>
        new TestCaseData(json, reason).SetArgDisplayNames(name);
}
