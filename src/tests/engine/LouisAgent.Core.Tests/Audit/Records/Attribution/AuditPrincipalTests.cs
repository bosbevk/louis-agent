using LouisAgent.Abstractions.Sessions;
using LouisAgent.Core.Audit.Integrity.Reading;
using LouisAgent.Core.Audit.Records;
using LouisAgent.Core.Audit.Records.Attribution;

namespace LouisAgent.Core.Tests.Audit.Records.Attribution;

/// <summary>
/// Whom a call was for, on its line: every kind of principal a host can name is written and read back by the one
/// strict reader exactly as it was, so an investigator reads what the host said.
/// </summary>
public class AuditPrincipalTests
{
    /// <summary>A call line that holds this principal, and nothing else that moves.</summary>
    private static AuditEvent.ToolCall CallFor(AuditPrincipal principal) => new("op-1", "call-1", "ReadNote",
        new AuditEffect(ReadOnly: true, Destructive: false, Idempotent: true, OpenWorld: false,
            Source: EffectSource.Declared), [], "5f1a0c3b9d2e4a68", AuditStage.Ended, AuditOutcome.Ran, "s-1", 1,
        "api", new AuditAttribution("coding", principal, AuditAuthority.OfPolicy("AskBeforePush")),
        new DateTimeOffset(2026, 12, 13, 9, 0, 0, TimeSpan.Zero))
    {
        Writer = "w-1",
    };

    /// <summary>Each kind of principal, with an id, reads back from its line as it was written.</summary>
    [TestCaseSource(nameof(Kinds))]
    public void EachKind_ReadsBackAsItWasWritten(PrincipalKind kind)
    {
        AuditEvent.ToolCall written = CallFor(new AuditPrincipal(kind, "who-1"));

        AuditEventReader.TryRead(AuditJson.BytesOf(written), out AuditEvent? read, out string? reason);

        Assert.That(read, Is.EqualTo(written), reason);
    }

    /// <summary>A line whose principal no host named reads back with no id.</summary>
    [Test]
    public void AnUnattributedLine_ReadsBackWithNoId()
    {
        AuditEvent.ToolCall written = CallFor(AuditPrincipal.Unattributed);

        AuditEventReader.TryRead(AuditJson.BytesOf(written), out AuditEvent? read, out string? reason);

        Assert.That(read, Is.EqualTo(written), reason);
    }

    /// <summary>Every kind a host can name.</summary>
    private static IEnumerable<PrincipalKind> Kinds() => Enum.GetValues<PrincipalKind>();
}
