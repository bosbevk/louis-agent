using LouisAgent.Api.Contracts.Budgets;
using LouisAgent.Web.Budgets.Drafts;

namespace LouisAgent.Web.Budgets.Tests.Drafts;

/// <summary>
/// The form's draft makes the budget the API takes: its id from who and what, its warnings from typed percents, and
/// none while the limit or a warning isn't a number; a kept budget comes back as the draft it was.
/// </summary>
public class BudgetDraftTests
{
    /// <summary>A day's budget for each visitor, typed as an admin would.</summary>
    private static BudgetDraft Typed(string warnAt = "50, 80") => new()
    {
        For = BudgetFor.EachVisitor,
        Scope = BudgetScope.Day,
        LimitUsd = 0.50m,
        WarnAt = warnAt,
        Action = BudgetAction.Stop
    };

    /// <summary>
    /// The draft makes the budget, its id who and what by their wire names, its percents as fractions.
    /// </summary>
    [Test]
    public void ADraft_MakesTheBudget() =>
        Assert.That(Typed().ToBudget() is { } budget
                    && budget with { WarnAt = [] } ==
                    new Budget("each-visitor-day", BudgetFor.EachVisitor, BudgetScope.Day, 0.50m, [],
                        BudgetAction.Stop)
                    && budget.WarnAt.SequenceEqual([0.5m, 0.8m]),
            Is.True);

    /// <summary>No warning typed is a budget that warns at none.</summary>
    [Test]
    public void NoWarningTyped_WarnsAtNone() => Assert.That(Typed(" ").ToBudget()!.WarnAt, Is.Empty);

    /// <summary>A warning that isn't a number, or no limit, makes no budget.</summary>
    [Test]
    public void SomethingThatIsntANumber_MakesNoBudget()
    {
        var noLimit = Typed();
        noLimit.LimitUsd = null;

        Assert.Multiple(() =>
        {
            Assert.That(Typed("50, lots").ToBudget(), Is.Null);
            Assert.That(noLimit.ToBudget(), Is.Null);
        });
    }

    /// <summary>A kept budget comes back as the draft that makes it again.</summary>
    [Test]
    public void AKeptBudget_ComesBackAsItsDraft()
    {
        var kept = Typed().ToBudget()!;

        var again = BudgetDraft.Of(kept).ToBudget()!;

        Assert.That((again with { WarnAt = [] }, again.WarnAt), Is.EqualTo((kept with { WarnAt = [] }, kept.WarnAt))
            .Using<(Budget, IReadOnlyList<decimal>)>((a, b) => a.Item1 == b.Item1 && a.Item2.SequenceEqual(b.Item2)));
    }
}
