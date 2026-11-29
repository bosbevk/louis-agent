using System.Net;
using LouisAgent.Api.Contracts.Budgets;
using LouisAgent.Api.Contracts.Budgets.Asks;
using LouisAgent.Api.Contracts.Budgets.Replies;
using LouisAgent.Web.Api;
using LouisAgent.Web.Budgets.Client;
using LouisAgent.Web.Budgets.Drafts;
using LouisAgent.Web.Budgets.Words;
using LouisAgent.Web.Budgets.Words.Parts;
using LouisAgent.Web.Storage;
using LouisAgent.Web.Usage;
using Microsoft.AspNetCore.Components;

namespace LouisAgent.Web.Budgets.Pages;

/// <summary>
/// The budgets page: the budgets and what was spent, read when it opens and again after every save, removal or
/// Reload. The form opens at its own address, <c>/admin/budgets/new</c> for a new budget and
/// <c>/admin/budgets/{id}</c> for a kept one, and a save goes back to the list. Amounts show in the currency the admin
/// picked, and redraw when it changes. A refused key shows the frame's key box, as on every admin page.
/// </summary>
/// <remarks>
/// It shows what it last read and never adds its own change to its copy (ADR 0042). Every place has its address
/// (ADR 0107): a form open is a link an admin can share or come back to. Louis's pick of the layout: the spending on
/// top, the form above the list, one row a budget, over a card a budget and over a page of its own for the form.
/// </remarks>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0042-the-web-shows-the-live-results.md">ADR 0042: the web shows the live results</seealso>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0107-every-section-has-an-address.md">ADR 0107: every section has an address</seealso>
public partial class BudgetsPage : IDisposable
{
    private BudgetsReply? _budgets;
    private IReadOnlyList<WaitingBudgetAsk>? _asks;
    private BudgetDraft? _draft;
    private string? _refused, _error;
    private bool _needsKey, _loading;

    [Inject] private BudgetsApi Api { get; set; } = null!;
    [Inject] private ChatStore Store { get; set; } = null!;
    [Inject] private CurrencyState Currency { get; set; } = null!;
    [Inject] private NavigationManager Navigation { get; set; } = null!;

    /// <summary>The form's address: <c>new</c>, a kept budget's id, or none for the list alone.</summary>
    [Parameter]
    public string? Id { get; set; }

    private static string Title => BudgetsWords.Words[BudgetsPart.Title];
    private static string Lead => BudgetsWords.Words[BudgetsPart.Lead];
    private static string AddText => BudgetsWords.Words[BudgetsPart.Add];
    private static string ReloadText => BudgetsWords.Words[BudgetsPart.Reload];
    private static string NoLedger => BudgetsWords.Words[BudgetsPart.NoLedger];

    /// <summary>Whether the form is a kept budget's.</summary>
    private bool IsKept => Id is { } id && id != BudgetAddress.New;

    /// <summary>
    /// Reads the admin's key and the currency, then the budgets, and redraws when the currency changes.
    /// </summary>
    protected override async Task OnInitializedAsync()
    {
        Currency.Changed += OnCurrencyChanged;
        if (!Store.Loaded) await Store.LoadAsync();
        await Currency.LoadAsync();
        await LoadAsync();
    }

    /// <summary>Opens the form the address names, each time it changes.</summary>
    protected override void OnParametersSet() => OpenForm();

    /// <summary>Stops listening, since the currency outlives the page.</summary>
    public void Dispose()
    {
        Currency.Changed -= OnCurrencyChanged;
        GC.SuppressFinalize(this);
    }

    /// <summary>
    /// Reads the budgets and the chats' asks waiting (F7.3); a refused key asks for the key, any other failure says
    /// what it was.
    /// </summary>
    private async Task LoadAsync()
    {
        _loading = true;
        _error = null;
        try
        {
            _budgets = await Api.ListAsync();
            _asks = await Api.WaitingAsync();
        }
        catch (AgentApiException ex)
        {
            _needsKey = ex.Status is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden;
            _error = ex.Message;
        }
        catch (HttpRequestException ex)
        {
            _error = ex.Message;
        }

        _loading = false;
        OpenForm();
    }

    /// <summary>The form the address names: a new budget's, a kept one's as it is, or none.</summary>
    /// <remarks>Guard clauses: no address, a new budget, then a kept one, once the list says what it is.</remarks>
    private void OpenForm()
    {
        _refused = null;
        if (Id is null)
        {
            _draft = null;
            return;
        }

        if (!IsKept)
        {
            _draft = new BudgetDraft();
            return;
        }

        var kept = _budgets?.Budgets.FirstOrDefault(budget => budget.Id == Id);
        _draft = kept is null ? null : BudgetDraft.Of(kept);
    }

    /// <summary>Saves the budget; kept, back to the list read again, refused, the API's reason on the form.</summary>
    private async Task SaveAsync(Budget budget)
    {
        if (await Api.SaveAsync(budget) is { } refused)
        {
            _refused = refused;
            return;
        }

        Navigation.NavigateTo(BudgetAddress.BudgetsPage);
        await LoadAsync();
    }

    /// <summary>Removes the budget, then reads the list again.</summary>
    private async Task RemoveAsync(string id)
    {
        await Api.RemoveAsync(id);
        await LoadAsync();
    }

    /// <summary>Approves the ask, so its chat may go on, then reads the page again.</summary>
    private async Task ApproveAsync(WaitingBudgetAsk ask)
    {
        await Api.ApproveAsync(ask);
        await LoadAsync();
    }

    /// <summary>Refuses the ask, so its chat stays at its limit, then reads the page again.</summary>
    private async Task RefuseAsync(WaitingBudgetAsk ask)
    {
        await Api.RefuseAsync(ask);
        await LoadAsync();
    }

    /// <summary>Redraws the amounts in the currency the admin picked.</summary>
    private void OnCurrencyChanged() => InvokeAsync(StateHasChanged);
}
