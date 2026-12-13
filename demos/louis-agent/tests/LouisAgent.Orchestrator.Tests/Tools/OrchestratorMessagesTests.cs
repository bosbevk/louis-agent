using LouisAgent.Orchestrator.Messages;
using LouisAgent.Abstractions.Testing.Messages;

namespace LouisAgent.Orchestrator.Tests.Tools;

/// <summary>The orchestrator's messages each name the record that fills their holes (ADR 0119).</summary>
[TestFixture]
public class OrchestratorMessagesTests
{
    /// <summary>A member's holes record holds exactly the holes of its template.</summary>
    [Test]
    public void EveryHolesRecord_MatchesItsTemplate()
    {
        var problems = MessageHoles.FindProblems(
            [typeof(OrchestratorToolMessage), typeof(OrchestratorLogMessage), typeof(OrchestratorErrorMessage)]);

        Assert.That(problems, Is.Empty);
    }

    /// <summary>Every tool and error text with holes names its record, so none is filled by another's.</summary>
    [Test]
    public void EveryToolMessageWithHoles_NamesItsRecord()
    {
        Type[] messageEnums = [typeof(OrchestratorToolMessage), typeof(OrchestratorErrorMessage)];

        var missing = MessageHoles.FindMissing(messageEnums);

        Assert.That(missing, Is.Empty, string.Join(Environment.NewLine, missing));
    }
}
