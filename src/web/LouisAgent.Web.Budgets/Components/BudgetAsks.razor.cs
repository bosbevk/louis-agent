using System.Globalization;
using LouisAgent.Api.Contracts.Budgets.Asks;
using LouisAgent.Web.Budgets.Words;
using LouisAgent.Web.Budgets.Words.Parts;
using LouisAgent.Web.Components.Admin.Overview;
using LouisAgent.Web.Usage;
using Microsoft.AspNetCore.Components;

namespace LouisAgent.Web.Budgets.Components;

/// <summary>
/// The chats' asks to go on past an ask budget (F7.3, Louis's "admin page + count"), one row each, with what its
/// chat spent in the currency the admin picked, when it asked in UTC, and buttons that ask the page to approve or
/// refuse it.
/// </summary>
public partial class BudgetAsks
{
    /// <summary>The asks waiting, oldest first, as the API listed them.</summary>
    [Parameter, EditorRequired]
    public IReadOnlyList<WaitingBudgetAsk> Asks { get; set; } = [];

    /// <summary>The currency the admin shows costs in; none shows them as charged.</summary>
    [Parameter]
    public CurrencyChoice? Choice { get; set; }

    /// <summary>Asks the page to approve this ask.</summary>
    [Parameter]
    public EventCallback<WaitingBudgetAsk> OnApprove { get; set; }

    /// <summary>Asks the page to refuse this ask.</summary>
    [Parameter]
    public EventCallback<WaitingBudgetAsk> OnRefuse { get; set; }

    private static string AsksTitle => BudgetsWords.Words[BudgetsPart.AsksTitle];
    private static string ColumnChat => BudgetsWords.Words[BudgetsPart.ColumnChat];
    private static string ColumnBudget => BudgetsWords.Words[BudgetsPart.ColumnBudget];
    private static string ColumnSpent => BudgetsWords.Words[BudgetsPart.Spent];
    private static string ColumnGiven => BudgetsWords.Words[BudgetsPart.ColumnGiven];
    private static string ColumnAsked => BudgetsWords.Words[BudgetsPart.ColumnAsked];
    private static string ApproveText => BudgetsWords.Words[BudgetsPart.Approve];
    private static string RefuseText => BudgetsWords.Words[BudgetsPart.Refuse];

    /// <summary>An ask's row key: its chat and its budget, which name one ask.</summary>
    private static string KeyOf(WaitingBudgetAsk ask) => $"{ask.Session}/{ask.BudgetId}";

    /// <summary>What the chat spent, in the admin's currency, or unknown.</summary>
    private string Money(decimal? usd) => OverviewMoney.Of(usd, "USD", Choice);

    /// <summary>When the chat asked, in UTC, to the minute.</summary>
    private static string AskedOf(WaitingBudgetAsk ask) =>
        $"{ask.AskedAt.UtcDateTime.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture)} UTC";
}
