using LouisAgent.Core.Usage.Budgets;
using LouisAgent.Core.Usage.Records;

namespace LouisAgent.Core.Tests.Usage.Records;

/// <summary>
/// A turn's scope carries the budgets' check and the warnings it gave (F7.2 step 2): a nested scope, a summary's or
/// a subagent's, keeps the turn's check, and a warning given inside it reaches the turn, where it is taken once.
/// </summary>
public class UsageScopeBudgetTests
{
    private static readonly BudgetWarning Warning = new("visitor-day", 0.8m, 0.41m, 0.50m, ToTheVisitor: true);

    /// <summary>A check that lets everything go.</summary>
    private sealed class GoCheck : IBudgetCheck
    {
        /// <summary>Go, always.</summary>
        public ValueTask<BudgetVerdict> BeforeAsync(UsageScope scope, CancellationToken cancellationToken) =>
            ValueTask.FromResult(BudgetVerdict.Go);
    }

    /// <summary>A scope opened inside the turn's keeps its check, so a summary's request is checked too.</summary>
    [Test]
    public void ANestedScope_KeepsTheTurnsCheck()
    {
        var check = new GoCheck();
        using var turn = UsageScope.Begin(check: check);

        using var summary = UsageScope.Begin(UsagePurpose.Summary);

        Assert.That(summary.Check, Is.SameAs(check));
    }

    /// <summary>A warning given in a nested scope reaches the turn, and is taken once.</summary>
    [Test]
    public void AWarningInANestedScope_ReachesTheTurn_AndIsTakenOnce()
    {
        using var turn = UsageScope.Begin(check: new GoCheck());
        using (var summary = UsageScope.Begin(UsagePurpose.Summary))
            summary.Warn(Warning);

        Assert.Multiple(() =>
        {
            Assert.That(turn.TakeWarnings(), Is.EqualTo(new[] { Warning }));
            Assert.That(turn.TakeWarnings(), Is.Empty, "taken once");
        });
    }
}
