using LouisAgent.Api.Contracts.Budgets;
using LouisAgent.Web.Budgets.Words.Parts;
using LouisAgent.Web.Words;

namespace LouisAgent.Web.Budgets.Words;

/// <summary>
/// The words the budgets page's code picks, one entry a part, and how each of a budget's choices and problems is said.
/// </summary>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0132-words-come-from-a-dictionary-factory.md">ADR 0132: words come from a dictionary factory</seealso>
public static class BudgetsWords
{
    /// <summary>Each part's words.</summary>
    public static readonly PartWords<BudgetsPart, string> Words = PartWords<BudgetsPart, string>.Of(part => part switch
    {
        BudgetsPart.Title => "Budgets",
        BudgetsPart.Lead => "Limits on what the agents may spend, with what they spent beside them.",
        BudgetsPart.Add => "Add budget",
        BudgetsPart.Reload => "Reload",
        BudgetsPart.Spent => "Spent",
        BudgetsPart.Today => "Today",
        BudgetsPart.ThisMonth => "This month",
        BudgetsPart.ByVisitors => "visitors",
        BudgetsPart.Busiest => "busiest visitor",
        BudgetsPart.Unpriced => "without a price",
        BudgetsPart.NoneYet => "No budgets yet. Nothing limits what the agents spend but the account's own limit.",
        BudgetsPart.ColumnFor => "For",
        BudgetsPart.ColumnCovers => "Covers",
        BudgetsPart.ColumnLimit => "Limit",
        BudgetsPart.ColumnUsed => "Used",
        BudgetsPart.ColumnWarns => "Warns at",
        BudgetsPart.ColumnThen => "At the limit",
        BudgetsPart.EachHasItsOwn => "each its own",
        BudgetsPart.NoWarnings => "none",
        BudgetsPart.Since => "since",
        BudgetsPart.UnpricedLeftOut =>
            """
            The amounts above leave these out. An answer that was stopped or failed still counts toward a budget, at
            the most it can have cost. So a budget can stop a chat while its known spending is under the limit.
            A model with no price counts for nothing, so a budget can also miss what it cost.
            """,
        BudgetsPart.Warned => "warned",
        BudgetsPart.Stopped => "stopped",
        BudgetsPart.Quiet => "quiet",
        BudgetsPart.Edit => "Edit",
        BudgetsPart.Remove => "Remove",
        BudgetsPart.NewBudget => "New budget",
        BudgetsPart.ChangeBudget => "Change the budget",
        BudgetsPart.KeptHowToChange =>
            "To change who it is for or what it covers, add a new budget and remove this one.",
        BudgetsPart.LimitLabel => "Limit, in US dollars",
        BudgetsPart.WarnLabel => "Warn at, in percent, such as 50, 80",
        BudgetsPart.Save => "Save",
        BudgetsPart.Cancel => "Cancel",
        BudgetsPart.NotANumber => "The limit and each warning are numbers.",
        BudgetsPart.CardNone => "No budgets yet.",
        BudgetsPart.CardNotRead => "Not read. You may not have access, or the API didn't answer.",
        BudgetsPart.AsksTitle => "Asks to go on",
        BudgetsPart.ColumnChat => "Chat",
        BudgetsPart.ColumnBudget => "Budget",
        BudgetsPart.ColumnGiven => "Given before",
        BudgetsPart.ColumnAsked => "Asked",
        BudgetsPart.Approve => "Approve",
        BudgetsPart.Refuse => "Refuse",
        BudgetsPart.AsksWaiting => "asks waiting",
        BudgetsPart.NoLedger =>
            """
            This host keeps no usage ledger, so it can't count what is spent and these budgets stop nothing.
            Turn the ledger on to have them work.
            """,
        _ => throw new ArgumentOutOfRangeException(nameof(part), part, null)
    });

    /// <summary>Who a budget is for, as the page says it.</summary>
    public static readonly PartWords<BudgetFor, string> For = PartWords<BudgetFor, string>.Of(who => who switch
    {
        BudgetFor.Everyone => "everyone",
        BudgetFor.Visitors => "the visitors",
        BudgetFor.EachVisitor => "each visitor",
        _ => throw new ArgumentOutOfRangeException(nameof(who), who, null)
    });

    /// <summary>What a budget covers, as the page says it.</summary>
    public static readonly PartWords<BudgetScope, string> Scope =
        PartWords<BudgetScope, string>.Of(scope => scope switch
        {
            BudgetScope.Session => "each chat",
            BudgetScope.Task => "each task",
            BudgetScope.Run => "each run",
            BudgetScope.Day => "a day",
            BudgetScope.Month => "a month",
            _ => throw new ArgumentOutOfRangeException(nameof(scope), scope, null)
        });

    /// <summary>What a budget does at its limit, as the page says it.</summary>
    public static readonly PartWords<BudgetAction, string> Action =
        PartWords<BudgetAction, string>.Of(action => action switch
        {
            BudgetAction.Warn => "warn",
            BudgetAction.Ask => "ask",
            BudgetAction.Stop => "stop",
            _ => throw new ArgumentOutOfRangeException(nameof(action), action, null)
        });

    /// <summary>A problem the budget names, in the sentence the form shows before anything is sent.</summary>
    public static readonly PartWords<BudgetProblem, string> Problem =
        PartWords<BudgetProblem, string>.Of(problem => problem switch
        {
            BudgetProblem.LimitNotPositive => "A budget's limit is more than $0.",
            BudgetProblem.WarnOutOfRange => "A budget warns at percents above 0 and below 100.",
            BudgetProblem.EachVisitorBeyondADay => "A budget for each visitor covers a day.",
            _ => throw new ArgumentOutOfRangeException(nameof(problem), problem, null)
        });
}
