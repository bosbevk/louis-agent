using System.Globalization;
using LouisAgent.Api.Contracts.Budgets;
using LouisAgent.Api.Contracts.Budgets.Replies;
using LouisAgent.Web.Budgets.Figures;
using LouisAgent.Web.Budgets.Words;
using LouisAgent.Web.Budgets.Words.Parts;
using LouisAgent.Web.Components.Admin.Overview;
using LouisAgent.Web.Usage;
using Microsoft.AspNetCore.Components;

namespace LouisAgent.Web.Budgets.Components;

/// <summary>
/// The budgets, one row each, with how much of each is used beside its limit, in the currency the admin picked, a
/// link to its own address to change it, and a button that asks the page to remove it.
/// </summary>
public partial class BudgetRows
{
    /// <summary>What a percent is of the whole.</summary>
    private const decimal Whole = 100m;

    /// <summary>The budgets, in the order the API listed them.</summary>
    [Parameter, EditorRequired]
    public IReadOnlyList<Budget> Budgets { get; set; } = [];

    /// <summary>What was spent, which each budget is read against.</summary>
    [Parameter, EditorRequired]
    public BudgetUseReply Use { get; set; } = null!;

    /// <summary>What each budget that warned or stopped today did (F7.2); the quiet ones aren't listed.</summary>
    [Parameter]
    public IReadOnlyList<BudgetToday> Today { get; set; } = [];

    /// <summary>Since when the day's counts were kept, when the host started today; none for the whole day.</summary>
    [Parameter]
    public DateTimeOffset? TodaySince { get; set; }

    /// <summary>The currency the admin shows costs in; none shows them as charged.</summary>
    [Parameter]
    public CurrencyChoice? Choice { get; set; }

    /// <summary>Asks the page to remove the budget with this id.</summary>
    [Parameter]
    public EventCallback<string> OnRemove { get; set; }

    private static string NoneYet => BudgetsWords.Words[BudgetsPart.NoneYet];
    private static string ColumnFor => BudgetsWords.Words[BudgetsPart.ColumnFor];
    private static string ColumnCovers => BudgetsWords.Words[BudgetsPart.ColumnCovers];
    private static string ColumnLimit => BudgetsWords.Words[BudgetsPart.ColumnLimit];
    private static string ColumnUsed => BudgetsWords.Words[BudgetsPart.ColumnUsed];
    private static string ColumnWarns => BudgetsWords.Words[BudgetsPart.ColumnWarns];
    private static string ColumnThen => BudgetsWords.Words[BudgetsPart.ColumnThen];

    /// <summary>
    /// The day's column, with since when its counts were kept when the host started today (FX271): the counts live in
    /// memory, so a restart starts them again.
    /// </summary>
    private string ColumnToday
    {
        get
        {
            string today = BudgetsWords.Words[BudgetsPart.Today];
            if (TodaySince is not { } since) return today;

            string time = since.UtcDateTime.ToString("HH:mm", CultureInfo.InvariantCulture);
            return $"{today}, {BudgetsWords.Words[BudgetsPart.Since]} {time} UTC";
        }
    }
    private static string Edit => BudgetsWords.Words[BudgetsPart.Edit];
    private static string Remove => BudgetsWords.Words[BudgetsPart.Remove];

    /// <summary>An amount in the admin's currency, or unknown.</summary>
    private string Money(decimal? usd) => OverviewMoney.Of(usd, "USD", Choice);

    /// <summary>How much of the budget is used: what was spent and its share, or that each has its own.</summary>
    private string UsedOf(Budget budget)
    {
        var used = BudgetUsed.Of(budget, Use);
        if (used.Each) return BudgetsWords.Words[BudgetsPart.EachHasItsOwn];
        return used.Percent is { } percent ? $"{Money(used.Spent)} · {percent}%" : Money(used.Spent);
    }

    /// <summary>
    /// What the budget did today: how many warnings it gave and requests it stopped, a count of 0 left out, or that
    /// it was quiet.
    /// </summary>
    private string TodayOf(Budget budget)
    {
        if (Today.FirstOrDefault(day => day.BudgetId == budget.Id) is not { } day)
            return BudgetsWords.Words[BudgetsPart.Quiet];

        var said = new List<string>();
        if (day.Warnings > 0) said.Add($"{BudgetsWords.Words[BudgetsPart.Warned]} {day.Warnings}");
        if (day.Stops > 0) said.Add($"{BudgetsWords.Words[BudgetsPart.Stopped]} {day.Stops}");
        return string.Join(" · ", said);
    }

    /// <summary>The percents the budget warns at, or none.</summary>
    private static string WarnsOf(Budget budget) => budget.WarnAt.Count == 0
        ? BudgetsWords.Words[BudgetsPart.NoWarnings]
        : string.Join(", ", budget.WarnAt.Select(fraction =>
            (fraction * Whole).ToString("0.##", CultureInfo.InvariantCulture) + "%"));
}
