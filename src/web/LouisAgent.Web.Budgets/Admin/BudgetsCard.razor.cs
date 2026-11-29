using LouisAgent.Api.Contracts.Budgets.Replies;
using LouisAgent.Web.Budgets.Client;
using LouisAgent.Web.Budgets.Words;
using LouisAgent.Web.Budgets.Words.Parts;
using LouisAgent.Web.Components.Admin.Overview;
using LouisAgent.Web.Usage;
using Microsoft.AspNetCore.Components;

namespace LouisAgent.Web.Budgets.Admin;

/// <summary>
/// The budgets' card on the admin's home: how many budgets there are, what was spent this month, in the currency
/// the admin shows costs in, and how many chats' asks to go on wait for the owner (F7.3, Louis's "admin page +
/// count"). It reads the same lists the page reads; a refused key is the base's to report.
/// </summary>
public partial class BudgetsCard
{
    private BudgetsReply? _budgets;
    private int _waiting;

    [Inject] private BudgetsApi Budgets { get; set; } = null!;
    [Inject] private CurrencyState Currency { get; set; } = null!;

    private static string Title => BudgetsWords.Words[BudgetsPart.Title];
    private static string None => BudgetsWords.Words[BudgetsPart.CardNone];
    private static string NotReadText => BudgetsWords.Words[BudgetsPart.CardNotRead];
    private static string CountName => BudgetsWords.Words[BudgetsPart.Title].ToLowerInvariant();
    private static string MonthName => BudgetsWords.Words[BudgetsPart.ThisMonth].ToLowerInvariant();
    private static string WaitingName => BudgetsWords.Words[BudgetsPart.AsksWaiting];

    /// <summary>What was spent this month, in the admin's currency, or unknown.</summary>
    private string MonthSpent => OverviewMoney.Of(_budgets?.Use.Month.Everyone, "USD", Currency.Current);

    /// <summary>Reads the rates for the admin's currency, then the budgets and the asks waiting.</summary>
    protected override async Task ReadAsync()
    {
        await Currency.LoadAsync();
        _budgets = await Budgets.ListAsync();
        _waiting = (await Budgets.WaitingAsync()).Count;
    }
}
