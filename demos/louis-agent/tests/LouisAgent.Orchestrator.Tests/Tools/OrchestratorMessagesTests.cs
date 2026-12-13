using System.Reflection;
using LouisAgent.Abstractions.Messages;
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
        var problems = MessageHoles.FindProblems([typeof(OrchestratorToolMessage), typeof(OrchestratorLogMessage)]);

        Assert.That(problems, Is.Empty);
    }

    /// <summary>Every answer to the model with holes names its record, so none is filled by another's.</summary>
    [Test]
    public void EveryToolMessageWithHoles_NamesItsRecord()
    {
        var missing = Enum.GetValues<OrchestratorToolMessage>()
            .Where(member => MessageText.Holes(MessageText.Template(member)).Any())
            .Where(member => typeof(OrchestratorToolMessage).GetField(member.ToString())!
                .GetCustomAttribute<HolesAttribute>() is null)
            .Select(member => member.ToString())
            .ToList();

        Assert.That(missing, Is.Empty);
    }
}
