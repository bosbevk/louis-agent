namespace LouisAgent.Web.Budgets.Words.Parts;

/// <summary>
/// The parts of the budgets page whose words the code picks, each with its words in <see cref="BudgetsWords"/>.
/// </summary>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0132-words-come-from-a-dictionary-factory.md">ADR 0132: words come from a dictionary factory</seealso>
public enum BudgetsPart
{
    /// <summary>The page's and the card's title.</summary>
    Title,

    /// <summary>What the page is for, under its title.</summary>
    Lead,

    /// <summary>The button that opens the form for a new budget.</summary>
    Add,

    /// <summary>The button that reads the budgets again.</summary>
    Reload,

    /// <summary>The spending card's title.</summary>
    Spent,

    /// <summary>The day's row of the spending card.</summary>
    Today,

    /// <summary>The month's row of the spending card.</summary>
    ThisMonth,

    /// <summary>What the visitors spent, beside everyone's.</summary>
    ByVisitors,

    /// <summary>The most one visitor spent today.</summary>
    Busiest,

    /// <summary>How many requests had no price, after the count.</summary>
    Unpriced,

    /// <summary>The list when there is no budget yet.</summary>
    NoneYet,

    /// <summary>The column of who a budget is for.</summary>
    ColumnFor,

    /// <summary>The column of what it covers.</summary>
    ColumnCovers,

    /// <summary>The column of its limit.</summary>
    ColumnLimit,

    /// <summary>The column of how much of it is used.</summary>
    ColumnUsed,

    /// <summary>The column of its warnings.</summary>
    ColumnWarns,

    /// <summary>The column of what it does at the limit.</summary>
    ColumnThen,

    /// <summary>A budget for each chat, task or run, which has no one number.</summary>
    EachHasItsOwn,

    /// <summary>A budget that warns at none.</summary>
    NoWarnings,

    /// <summary>What the requests without a price mean for the budgets (FX270).</summary>
    UnpricedLeftOut,

    /// <summary>Before the time the day's counts were kept from, when the host started today (FX271).</summary>
    Since,

    /// <summary>Before how many warnings a budget gave today (F7.2).</summary>
    Warned,

    /// <summary>Before how many requests a budget stopped today (F7.2).</summary>
    Stopped,

    /// <summary>A budget that neither warned nor stopped today (F7.2).</summary>
    Quiet,

    /// <summary>A row's edit link.</summary>
    Edit,

    /// <summary>A row's remove button.</summary>
    Remove,

    /// <summary>The form's title for a new budget.</summary>
    NewBudget,

    /// <summary>The form's title for a kept budget.</summary>
    ChangeBudget,

    /// <summary>The form's line for a kept budget, on how its who and what are changed.</summary>
    KeptHowToChange,

    /// <summary>The limit's label, in US dollars.</summary>
    LimitLabel,

    /// <summary>The warnings' label, as percents.</summary>
    WarnLabel,

    /// <summary>The form's save button.</summary>
    Save,

    /// <summary>The form's cancel link.</summary>
    Cancel,

    /// <summary>The form's line when the limit or a warning isn't a number.</summary>
    NotANumber,

    /// <summary>The card's line when there is no budget yet.</summary>
    CardNone,

    /// <summary>The card's line when the list couldn't be read.</summary>
    CardNotRead,

    /// <summary>The heading over the chats' asks to go on past an ask budget (F7.3).</summary>
    AsksTitle,

    /// <summary>The asks' column naming the chat.</summary>
    ColumnChat,

    /// <summary>The asks' column naming the budget the chat stopped at.</summary>
    ColumnBudget,

    /// <summary>The asks' column with how many more limits the chat was already given.</summary>
    ColumnGiven,

    /// <summary>The asks' column with when the chat asked.</summary>
    ColumnAsked,

    /// <summary>The button that lets the chat go on.</summary>
    Approve,

    /// <summary>The button that keeps the chat at its limit.</summary>
    Refuse,

    /// <summary>The card's figure naming the asks that wait.</summary>
    AsksWaiting,

    /// <summary>The line over the budgets on a host that keeps no ledger, so they stop nothing (FX275).</summary>
    NoLedger
}
