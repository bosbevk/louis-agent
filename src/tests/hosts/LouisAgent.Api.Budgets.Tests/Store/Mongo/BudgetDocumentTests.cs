using LouisAgent.Api.Budgets.Store.Mongo;
using LouisAgent.Api.Contracts.Budgets;

namespace LouisAgent.Api.Budgets.Tests.Store.Mongo;

/// <summary>
/// A budget goes into its document by wire names and comes back as it was; a choice the budgets don't know fails loud
/// instead of turning into another budget.
/// </summary>
public class BudgetDocumentTests
{
    /// <summary>A month's budget for everyone, warned twice, that asks at the limit.</summary>
    private static Budget Month() =>
        new("month", BudgetFor.Everyone, BudgetScope.Month, 20m, [0.5m, 0.9m], BudgetAction.Ask);

    /// <summary>The document keeps each choice by its wire name.</summary>
    [Test]
    public void TheDocument_KeepsTheChoicesByTheirWireNames()
    {
        var document = BudgetDocument.Of(Month() with { For = BudgetFor.EachVisitor, Scope = BudgetScope.Day });

        Assert.That(new[] { document.For, document.Scope, document.Action },
            Is.EqualTo(new[] { "each-visitor", "day", "ask" }));
    }

    /// <summary>A budget comes back from its document as it went in.</summary>
    [Test]
    public void ABudget_ComesBackAsItWentIn()
    {
        var back = BudgetDocument.Of(Month()).ToBudget();

        Assert.Multiple(() =>
        {
            Assert.That(back with { WarnAt = [] }, Is.EqualTo(Month() with { WarnAt = [] }));
            Assert.That(back.WarnAt, Is.EqualTo(new[] { 0.5m, 0.9m }));
        });
    }

    /// <summary>A stored scope no budget has is refused, naming the budget and the word.</summary>
    [Test]
    public void AnUnknownStoredChoice_FailsLoud()
    {
        var document = BudgetDocument.Of(Month()) with { Scope = "week" };

        var refused = Assert.Throws<InvalidOperationException>(() => document.ToBudget());

        Assert.That(refused!.Message, Does.Contain("'month'").And.Contain("'week'"));
    }

    /// <summary>
    /// An empty choice names nothing, which the parser takes as no choice at all; it fails loud with the same words,
    /// not with .NET's own about a missing value.
    /// </summary>
    [Test]
    public void AnEmptyStoredChoice_FailsLoud_InOurWords()
    {
        var document = BudgetDocument.Of(Month()) with { Scope = "" };

        var refused = Assert.Throws<InvalidOperationException>(() => document.ToBudget());

        Assert.That(refused!.Message, Does.Contain("'month'").And.Contain("''"));
    }
}
