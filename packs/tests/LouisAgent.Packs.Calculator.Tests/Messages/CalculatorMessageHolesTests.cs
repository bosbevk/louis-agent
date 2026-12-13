using LouisAgent.Packs.Calculator.Messages;
using LouisAgent.Abstractions.Testing.Messages;

namespace LouisAgent.Packs.Calculator.Tests.Messages;

/// <summary>
/// Every message of the calculator with holes in its text names the record that fills them, and the record's
/// properties are exactly those holes, so a misspelt hole fails here rather than in a chat (ADR 0119).
/// </summary>
public class CalculatorMessageHolesTests
{
    /// <summary>Each of the calculator's texts with holes has a matching record.</summary>
    [Test]
    public void EveryMessageWithHoles_NamesItsRecord() =>
        Assert.That(MessageHoles.FindProblems([typeof(CalculatorToolMessage)]), Is.Empty);
}
