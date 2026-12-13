using LouisAgent.Packs.Calculator.Messages;
using LouisAgent.Abstractions.Testing.Messages;

namespace LouisAgent.Packs.Calculator.Tests.Messages;

/// <summary>
/// Every message of the calculator with holes in its text names the record that fills them, and the record's
/// properties are exactly those holes, so a misspelt hole fails here rather than in a chat (ADR 0119).
/// </summary>
public class CalculatorMessageHolesTests
{
    /// <summary>Each of the calculator's texts with holes names a record that matches its holes.</summary>
    [Test]
    public void EveryMessageWithHoles_NamesItsRecord()
    {
        Type[] messageEnums = [typeof(CalculatorToolMessage)];

        Assert.That(MessageHoles.FindProblems(messageEnums), Is.Empty);
        var missing = MessageHoles.FindMissing(messageEnums);
        Assert.That(missing, Is.Empty, string.Join(Environment.NewLine, missing));
    }
}
