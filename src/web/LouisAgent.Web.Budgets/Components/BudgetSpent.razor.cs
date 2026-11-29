using LouisAgent.Api.Contracts.Budgets.Replies;
using LouisAgent.Web.Budgets.Words;
using LouisAgent.Web.Budgets.Words.Parts;
using LouisAgent.Web.Components.Admin.Overview;
using LouisAgent.Web.Usage;
using Microsoft.AspNetCore.Components;

namespace LouisAgent.Web.Budgets.Components;

/// <summary>
/// What was spent, at the top of the budgets page: the day and the month, by everyone and by the visitors, the busiest
/// visitor's day, and how many requests nobody priced. Amounts are the ledger's US dollars, shown in the currency the
/// admin picked, and unknown when nothing was priced, never $0.
/// </summary>
public partial class BudgetSpent
{
    /// <summary>What was spent, as the API added it up.</summary>
    [Parameter, EditorRequired] public BudgetUseReply Use { get; set; } = null!;

    /// <summary>The currency the admin shows costs in; none shows them as charged.</summary>
    [Parameter] public CurrencyChoice? Choice { get; set; }

    private static string SpentTitle => BudgetsWords.Words[BudgetsPart.Spent];
    private static string TodayName => BudgetsWords.Words[BudgetsPart.Today];
    private static string MonthName => BudgetsWords.Words[BudgetsPart.ThisMonth];
    private static string TodayVisitorsName => $"{TodayName.ToLowerInvariant()}, {VisitorsName}";
    private static string MonthVisitorsName => $"{MonthName.ToLowerInvariant()}, {VisitorsName}";
    private static string VisitorsName => BudgetsWords.Words[BudgetsPart.ByVisitors];
    private static string BusiestName => BudgetsWords.Words[BudgetsPart.Busiest];
    private static string UnpricedName => BudgetsWords.Words[BudgetsPart.Unpriced];
    private static string UnpricedLeftOut => BudgetsWords.Words[BudgetsPart.UnpricedLeftOut];

    /// <summary>An amount in the admin's currency, or unknown.</summary>
    private string Money(decimal? usd) => OverviewMoney.Of(usd, "USD", Choice);
}
