using LouisAgent.Api.Contracts.Budgets;
using LouisAgent.Api.Contracts.Budgets.Replies;
using LouisAgent.Web.Budgets.Figures;

namespace LouisAgent.Web.Budgets.Tests.Figures;

/// <summary>
/// Each budget is read against the spending figure it covers: the day or the month, by everyone or the visitors, the
/// busiest visitor's day; one for each chat, task or run has no one number; unknown stays unknown.
/// </summary>
public class BudgetUsedTests
{
    /// <summary>Today $1.90 (visitors $0.90), the month $2.00 (visitors $1.00), the busiest visitor $0.50.</summary>
    private static readonly BudgetUseReply Use =
        new(new BudgetPeriodUse(1.90m, 0.90m), new BudgetPeriodUse(2.00m, 1.00m), 0.50m, 0);

    /// <summary>A budget of $20 for these and this scope, warned at nothing, that stops.</summary>
    private static Budget Of(BudgetFor who, BudgetScope scope, decimal limit = 20m) =>
        new("x", who, scope, limit, [], BudgetAction.Stop);

    /// <summary>
    /// Each budget for the day or the month is read against its own figure, with its share of the limit.
    /// </summary>
    [TestCase(BudgetFor.Everyone, BudgetScope.Day, "1.90", 9)]
    [TestCase(BudgetFor.Everyone, BudgetScope.Month, "2.00", 10)]
    [TestCase(BudgetFor.Visitors, BudgetScope.Day, "0.90", 4)]
    [TestCase(BudgetFor.Visitors, BudgetScope.Month, "1.00", 5)]
    [TestCase(BudgetFor.EachVisitor, BudgetScope.Day, "0.50", 2)]
    public void ADaysOrAMonthsBudget_IsReadAgainstItsFigure(BudgetFor who, BudgetScope scope, decimal spent,
        int percent) =>
        Assert.That(BudgetUsed.Of(Of(who, scope), Use), Is.EqualTo(new BudgetUsed(spent, percent, false)));

    /// <summary>A budget for each chat, task or run has no one number: each has its own.</summary>
    [TestCase(BudgetScope.Session)]
    [TestCase(BudgetScope.Task)]
    [TestCase(BudgetScope.Run)]
    public void ABudgetForEach_HasNoOneNumber(BudgetScope scope) =>
        Assert.That(BudgetUsed.Of(Of(BudgetFor.Everyone, scope), Use), Is.EqualTo(new BudgetUsed(null, null, true)));

    /// <summary>Spending nobody priced is unknown, not 0, and so is its share.</summary>
    [Test]
    public void UnknownSpending_StaysUnknown()
    {
        var nothingPriced = Use with { Month = new BudgetPeriodUse(null, null) };

        Assert.That(BudgetUsed.Of(Of(BudgetFor.Everyone, BudgetScope.Month), nothingPriced),
            Is.EqualTo(new BudgetUsed(null, null, false)));
    }

    /// <summary>Past the limit, the share says so: more than 100.</summary>
    [Test]
    public void PastTheLimit_TheShareIsOverAHundred() =>
        Assert.That(BudgetUsed.Of(Of(BudgetFor.EachVisitor, BudgetScope.Day, 0.25m), Use).Percent, Is.EqualTo(200));
}
