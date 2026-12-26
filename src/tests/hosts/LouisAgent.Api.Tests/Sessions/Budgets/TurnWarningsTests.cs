using LouisAgent.Api.Sessions.Budgets;
using LouisAgent.Core.Logging;
using LouisAgent.Core.Usage.Budgets;

namespace LouisAgent.Api.Tests.Sessions.Budgets;

/// <summary>What the log says when a budget passes a warning.</summary>
public class TurnWarningsTests
{
    /// <summary>
    /// The line says the warning passed and what is known to be spent apart, since a stopped answer can pass one with
    /// less than that spent.
    /// </summary>
    [Test]
    public void AWarningsLine_SaysTheWarning_AndTheKnownCostApart()
    {
        var original = Console.Error;
        using var stderr = new StringWriter();
        Console.SetError(stderr);
        try
        {
            AgentLogging.Configure(null);
            TurnWarnings.Write(new BudgetWarning("chat-cap", 0.5m, 0.02m, 0.10m, ToTheVisitor: true), "s1");
        }
        finally
        {
            Console.SetError(original);
            AgentLogging.Configure(null);
        }

        Assert.That(stderr.ToString(), Does.Contain("""
            Budget chat-cap passed 50% of its $0.10 limit in session s1. $0.02 is known to be spent, and an answer that was stopped or failed counts at the most it could cost
            """));
    }
}
