using LouisAgent.Abstractions.Testing.Messages;
using LouisAgent.AuditCheck.Messages;

namespace LouisAgent.AuditCheck.Tests;

/// <summary>
/// Every text of the audit check with holes in it names the record that fills them, and the record's properties are
/// exactly those holes (ADR 0119).
/// </summary>
public class AuditCheckMessageHolesTests
{
    /// <summary>Each of the tool's texts with holes names a record that matches its holes.</summary>
    [Test]
    public void EveryMessageWithHoles_NamesItsRecord()
    {
        Type[] messageEnums = [typeof(AuditCheckText)];

        Assert.That(MessageHoles.FindProblems(messageEnums), Is.Empty);
        var missing = MessageHoles.FindMissing(messageEnums);
        Assert.That(missing, Is.Empty, string.Join(Environment.NewLine, missing));
    }
}
