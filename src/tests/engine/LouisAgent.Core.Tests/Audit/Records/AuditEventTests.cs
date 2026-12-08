using System.Text.Json;
using LouisAgent.Core.Audit.Records;

namespace LouisAgent.Core.Tests.Audit.Records;

/// <summary>
/// An audit record's JSON: camelCase names, enums by name, an unknown outcome written as null on a start, and the
/// recording only on a call that was played back.
/// </summary>
public class AuditEventTests
{
    private static readonly AuditEvent Ended = new("op-1", null, "ReadFile",
        new AuditEffect(ReadOnly: true, Destructive: false, Idempotent: true, OpenWorld: false), AuditStage.Ended,
        AuditOutcome.PlayedBack, null, null, "mcp", new DateTimeOffset(2026, 12, 7, 10, 0, 0, TimeSpan.Zero))
    {
        Writer = "w-1",
    };

    /// <summary>The record's JSON is pinned, since a line's hash covers it exactly as written.</summary>
    [Test]
    public void ARecord_IsWrittenAsPinned()
    {
        // One line: the raw text's line breaks are only there to keep it readable.
        string expected = """
            {"operation":"op-1","call":null,"tool":"ReadFile",
            "effect":{"readOnly":true,"destructive":false,"idempotent":true,"openWorld":false},"stage":"ended",
            "outcome":"playedBack","session":null,"turn":null,"host":"mcp","at":"2026-12-07T10:00:00+00:00",
            "writer":"w-1"}
            """.ReplaceLineEndings("");

        Assert.That(JsonSerializer.Serialize(Ended, AuditJson.Options), Is.EqualTo(expected));
    }

    /// <summary>The recording is written only when there is one, and read back as it was.</summary>
    [Test]
    public void TheRecording_IsWrittenOnlyWhenThereIsOne()
    {
        AuditEvent replayed = Ended with { Recording = "trial-9" };

        string json = JsonSerializer.Serialize(replayed, AuditJson.Options);

        Assert.Multiple(() =>
        {
            Assert.That(json, Does.EndWith(",\"recording\":\"trial-9\"}"));
            Assert.That(JsonSerializer.Deserialize<AuditEvent>(json, AuditJson.Options), Is.EqualTo(replayed));
        });
    }
}
