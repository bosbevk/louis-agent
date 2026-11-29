using System.Text.Json.Serialization;

namespace LouisAgent.Api.Contracts.Budgets;

/// <summary>
/// A limit on what the agent may spend, set by an admin: who it is for, what it covers, how many US dollars, when it
/// warns on the way, and what it does at the limit. It can say what is wrong with itself.
/// </summary>
/// <remarks>
/// Notification (Fowler, "Replacing Throwing Exceptions with Notification in Validations"): the check gathers every
/// problem at once and names each one, instead of throwing at the first. So an admin hears all that is wrong in one
/// answer, and the API and the page run the same check, each wording it in its own texts. Louis's pick, over .NET's
/// own validation (a package, and messages on the model) and over guard clauses in the handler (a check the page
/// couldn't run, and not on the type).
/// </remarks>
/// <param name="Id">The budget's name in its address, such as <c>visitor-day</c>.</param>
/// <param name="For">Who it is for.</param>
/// <param name="Scope">What its limit covers.</param>
/// <param name="LimitUsd">The limit, in US dollars, the currency the ledger prices in.</param>
/// <param name="WarnAt">The fractions of the limit it warns at on the way, such as 0.8; none warns at none.</param>
/// <param name="Action">What it does at the limit.</param>
/// <seealso href="https://martinfowler.com/articles/replaceThrowWithNotification.html">Fowler: replacing throwing exceptions with notification in validations</seealso>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0040-records-for-values-classes-for-things.md">ADR 0040: records for values, classes for things</seealso>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0123-ask-the-type.md">ADR 0123: ask the type</seealso>
public sealed record Budget(
    string Id,
    BudgetFor For,
    BudgetScope Scope,
    decimal LimitUsd,
    IReadOnlyList<decimal> WarnAt,
    BudgetAction Action)
{
    /// <summary>Whether it limits each visitor's day, the limit they see as theirs; worked out, not sent.</summary>
    [JsonIgnore]
    public bool LimitsEachVisitorsDay => For == BudgetFor.EachVisitor && Scope == BudgetScope.Day;

    /// <summary>
    /// Whether a visitor sees its warnings in their chat: one on a chat, or on each visitor's day, is theirs; one on
    /// everyone's or all the visitors' day or month is the admin's. Worked out, not sent.
    /// </summary>
    [JsonIgnore]
    public bool IsTheVisitorsOwn => Scope == BudgetScope.Session || For == BudgetFor.EachVisitor;

    /// <summary>Everything wrong with this budget, each named once; none when it can be kept.</summary>
    public IReadOnlyList<BudgetProblem> FindProblems()
    {
        var problems = new List<BudgetProblem>();
        if (LimitUsd <= 0)
            problems.Add(BudgetProblem.LimitNotPositive);
        // A warning is a fraction strictly between nothing spent and the whole limit.
        if (WarnAt.Any(fraction => fraction is <= 0 or >= 1))
            problems.Add(BudgetProblem.WarnOutOfRange);
        if (For == BudgetFor.EachVisitor && Scope != BudgetScope.Day)
            problems.Add(BudgetProblem.EachVisitorBeyondADay);
        return problems;
    }
}
