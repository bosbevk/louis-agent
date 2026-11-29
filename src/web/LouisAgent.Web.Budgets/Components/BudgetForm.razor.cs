using LouisAgent.Api.Contracts.Budgets;
using LouisAgent.Web.Budgets.Drafts;
using LouisAgent.Web.Budgets.Words;
using LouisAgent.Web.Budgets.Words.Parts;
using Microsoft.AspNetCore.Components;

namespace LouisAgent.Web.Budgets.Components;

/// <summary>
/// A budget's form: a new one, or a kept one whose who and what stay fixed, since they are its id, and are said in
/// words with how to change them, never as fields that do nothing (Louis's pick, "Show as words"). On Save it checks
/// the budget as the API will (<c>Budget.FindProblems</c>) and says what is wrong before anything is sent; then it
/// hands the budget to the page, and shows the API's own reason when the page says it was refused.
/// </summary>
public partial class BudgetForm
{
    private bool _saving;
    private string? _wrongHere;

    /// <summary>The budget as typed so far.</summary>
    [Parameter, EditorRequired]
    public BudgetDraft Draft { get; set; } = null!;

    /// <summary>Whether this is a kept budget being changed, whose who and what stay fixed.</summary>
    [Parameter]
    public bool Kept { get; set; }

    /// <summary>The API's reason, when it refused the last save.</summary>
    [Parameter]
    public string? Refused { get; set; }

    /// <summary>Asks the page to save the budget.</summary>
    [Parameter]
    public EventCallback<Budget> OnSave { get; set; }

    private string Heading => BudgetsWords.Words[Kept ? BudgetsPart.ChangeBudget : BudgetsPart.NewBudget];
    private static string HowToChange => BudgetsWords.Words[BudgetsPart.KeptHowToChange];
    private static string ColumnFor => BudgetsWords.Words[BudgetsPart.ColumnFor];
    private static string ColumnCovers => BudgetsWords.Words[BudgetsPart.ColumnCovers];
    private static string ColumnThen => BudgetsWords.Words[BudgetsPart.ColumnThen];
    private static string LimitLabel => BudgetsWords.Words[BudgetsPart.LimitLabel];
    private static string WarnLabel => BudgetsWords.Words[BudgetsPart.WarnLabel];
    private static string Save => BudgetsWords.Words[BudgetsPart.Save];
    private static string Cancel => BudgetsWords.Words[BudgetsPart.Cancel];

    /// <summary>
    /// A kept budget's who and what in words, such as "each visitor, a day", over its fields; none for a new one,
    /// which asks for them.
    /// </summary>
    private string? Whose => Kept ? $"{BudgetsWords.For[Draft.For]}, {BudgetsWords.Scope[Draft.Scope]}" : null;

    /// <summary>What is wrong: found here before sending, else the API's reason.</summary>
    private string? Wrong => _wrongHere ?? Refused;

    /// <summary>Checks the budget here first, then hands it to the page to save.</summary>
    private async Task SaveAsync()
    {
        _wrongHere = null;
        if (Draft.ToBudget() is not { } budget)
        {
            _wrongHere = BudgetsWords.Words[BudgetsPart.NotANumber];
            return;
        }

        if (budget.FindProblems() is { Count: > 0 } problems)
        {
            _wrongHere = string.Join(" ", problems.Select(problem => BudgetsWords.Problem[problem]));
            return;
        }

        _saving = true;
        await OnSave.InvokeAsync(budget);
        _saving = false;
    }
}
