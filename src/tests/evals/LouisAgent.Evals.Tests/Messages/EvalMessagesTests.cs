using LouisAgent.Evals.Messages;
using LouisAgent.Abstractions.Testing.Messages;

namespace LouisAgent.Evals.Tests.Messages;

/// <summary>
/// The evals' texts keep their holes honest (ADR 0119): every member with holes names its record, and the record's
/// properties are the template's holes, no more and no fewer.
/// </summary>
public class EvalMessagesTests
{
    /// <summary>Each of the evals' texts with holes names a record that matches its holes.</summary>
    [Test]
    public void EveryMessage_NamesItsHolesRecord_AndItMatches()
    {
        Type[] messageEnums =
        [
            typeof(EvalFileMessage), typeof(FactMessage),
            typeof(JudgeMessage), typeof(SessionMessage), typeof(RunMessage),
            typeof(CatalogMessage)
        ];

        Assert.That(MessageHoles.FindProblems(messageEnums), Is.Empty);
        var missing = MessageHoles.FindMissing(messageEnums);
        Assert.That(missing, Is.Empty, string.Join(Environment.NewLine, missing));
    }
}
