using LouisAgent.Abstractions.Testing.Messages;
using LouisAgent.Packs.Triage.Messages;

namespace LouisAgent.Packs.Triage.Tests.Messages;

/// <summary>
/// Every message of the triage pack with holes in its text names the record that fills them, and the record's
/// properties are exactly those holes (ADR 0119).
/// </summary>
public class TriageMessageHolesTests
{
    /// <summary>Each of the triage pack's texts with holes names a record that matches its holes.</summary>
    [Test]
    public void EveryMessageWithHoles_NamesItsRecord()
    {
        Type[] messageEnums = [typeof(TriageToolMessage)];

        Assert.That(MessageHoles.FindProblems(messageEnums), Is.Empty);
        var missing = MessageHoles.FindMissing(messageEnums);
        Assert.That(missing, Is.Empty, string.Join(Environment.NewLine, missing));
    }
}
