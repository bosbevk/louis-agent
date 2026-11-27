using System.Text.Json;
using LouisAgent.Api.Contracts.Budgets;

namespace LouisAgent.Api.Tests.Budgets;

/// <summary>
/// A budget says everything wrong with itself at once, and travels by its wire names, refusing what it doesn't know.
/// </summary>
public class BudgetTests
{
    /// <summary>A day's budget for each visitor: half a dollar, a warning at 80%, then stop.</summary>
    private static Budget VisitorDay() =>
        new("visitor-day", BudgetFor.EachVisitor, BudgetScope.Day, 0.50m, [0.8m], BudgetAction.Stop);

    /// <summary>A budget that can be kept has nothing wrong with it.</summary>
    [Test]
    public void AGoodBudget_HasNoProblems() => Assert.That(VisitorDay().FindProblems(), Is.Empty);

    /// <summary>Nothing could ever be spent under a limit of nothing, or less.</summary>
    [TestCase(0)]
    [TestCase(-1)]
    public void ALimitOfNothingOrLess_IsAProblem(decimal limit)
    {
        var budget = VisitorDay() with { LimitUsd = limit };

        Assert.That(budget.FindProblems(), Is.EqualTo(new[] { BudgetProblem.LimitNotPositive }));
    }

    /// <summary>A warning at nothing spent, or at the whole limit or past it, would tell nobody anything new.</summary>
    [TestCase(0)]
    [TestCase(1)]
    [TestCase(1.5)]
    public void AWarningOutsideTheLimit_IsAProblem(decimal fraction)
    {
        var budget = VisitorDay() with { WarnAt = [0.5m, fraction] };

        Assert.That(budget.FindProblems(), Is.EqualTo(new[] { BudgetProblem.WarnOutOfRange }));
    }

    /// <summary>A visitor is only known by the day's hash, so their budget can't cover more than a day.</summary>
    [TestCase(BudgetScope.Month)]
    [TestCase(BudgetScope.Session)]
    public void EachVisitorsBudget_BeyondADay_IsAProblem(BudgetScope scope)
    {
        var budget = VisitorDay() with { Scope = scope };

        Assert.That(budget.FindProblems(), Is.EqualTo(new[] { BudgetProblem.EachVisitorBeyondADay }));
    }

    /// <summary>Every problem is named in one answer, not only the first.</summary>
    [Test]
    public void EveryProblem_IsNamedAtOnce()
    {
        var budget = VisitorDay() with { LimitUsd = 0, WarnAt = [1m], Scope = BudgetScope.Month };

        Assert.That(budget.FindProblems(), Is.EquivalentTo(new[]
        {
            BudgetProblem.LimitNotPositive, BudgetProblem.WarnOutOfRange, BudgetProblem.EachVisitorBeyondADay
        }));
    }

    /// <summary>A budget is written with snake_case names and its choices by their wire names.</summary>
    [Test]
    public void ABudget_IsWrittenByItsWireNames()
    {
        string json = JsonSerializer.Serialize(VisitorDay(), BudgetJson.Options);

        string expected = """{"id":"visitor-day","for":"each-visitor","scope":"day","limit_usd":0.50,"warn_at":[""" +
                          """0.8],"action":"stop"}""";
        Assert.That(json, Is.EqualTo(expected));
    }

    /// <summary>A scope the list doesn't have, or a number in its place, is refused rather than guessed.</summary>
    [TestCase("\"week\"")]
    [TestCase("3")]
    public void AnUnknownScope_IsRefused(string scope)
    {
        string json = $$"""{"id":"x","for":"everyone","scope":{{scope}},"limit_usd":1,"warn_at":[],"action":"warn"}""";

        Assert.Throws<JsonException>(() => JsonSerializer.Deserialize<Budget>(json, BudgetJson.Options));
    }
}
