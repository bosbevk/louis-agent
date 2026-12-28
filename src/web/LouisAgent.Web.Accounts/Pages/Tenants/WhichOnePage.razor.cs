using System.Net;
using LouisAgent.Accounts.Contracts;
using LouisAgent.Accounts.Contracts.Tenants;
using LouisAgent.Web.Accounts.Client;
using LouisAgent.Web.Accounts.Client.Navigation;
using LouisAgent.Web.Accounts.Text;
using LouisAgent.Web.Controls.Rows;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;

namespace LouisAgent.Web.Accounts.Pages.Tenants;

/// <summary>
/// Picks the tenant a person works in, out of their own here: with one they go straight in, with none to the page
/// that says so, and a picked one is loaded fresh.
/// </summary>
public partial class WhichOnePage
{
    public const string Address = "choose";

    private readonly Dictionary<string, RowButton> _rows = [];
    private IReadOnlyList<TenantChoice>? _choices;
    private string? _notice, _opening;
    private bool _focusFirst;

    [Inject] private AccountApi Api { get; set; } = null!;
    [Inject] private AccountState State { get; set; } = null!;
    [Inject] private AccountText AccountText { get; set; } = null!;
    [Inject] private IServiceProvider Services { get; set; } = null!;
    [Inject] private NavigationManager Navigation { get; set; } = null!;

    /// <summary>Where to go once one is picked (<c>?returnUrl=</c>), checked before it's followed.</summary>
    [Parameter, SupplyParameterFromQuery]
    public string? ReturnUrl { get; set; }

    private TenantWords Words => Services.GetService<TenantWords>() ?? new TenantWords();

    /// <summary>Somebody who is already in one came to switch.</summary>
    private bool IsSwitch => _choices?.Any(choice => choice.Chosen) == true;

    /// <summary>Reads who is signed in and their tenants, both afresh.</summary>
    protected override async Task OnInitializedAsync()
    {
        await State.LoadAsync();
        if (!State.SignedIn)
        {
            GoToSignIn();
            return;
        }

        if (await ReadAsync() is not { } choices) return;

        if (choices is [var only]) await OpenAsync(only);
        else Show(choices);
    }

    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (!_focusFirst || _choices is not [var first, ..]) return;

        _focusFirst = false;
        await _rows[first.Id].FocusAsync();
    }

    private string? SecondLineOf(TenantChoice choice) => choice switch
    {
        _ when choice.Id == _opening => Words.Opening,
        { Chosen: true } => Words.HereNow,
        _ => null
    };

    /// <summary>Lists these, or goes to the page for somebody with none.</summary>
    private void Show(IReadOnlyList<TenantChoice> choices)
    {
        if (choices is [])
        {
            Navigation.NavigateTo(NoAccessPage.Address, replace: true);
            return;
        }

        _choices = choices;
    }

    /// <summary>The person's own, by name; none when they couldn't be read, and the page says why.</summary>
    private async Task<IReadOnlyList<TenantChoice>?> ReadAsync()
    {
        try
        {
            var reply = await Api.ReadTenantsAsync();
            return [.. reply.Tenants.OrderBy(choice => choice.Name, StringComparer.CurrentCultureIgnoreCase)];
        }
        catch (AccountApiException ex) when (ex.Status == HttpStatusCode.Unauthorized)
        {
            GoToSignIn();
        }
        catch (Exception ex) when (ex is AccountApiException or HttpRequestException)
        {
            _notice = AccountText.SomethingWentWrong;
        }

        return null;
    }

    private Task PickAsync(TenantChoice choice)
    {
        if (!choice.Chosen) return OpenAsync(choice);

        // The one they are in: back they go, and nothing changes.
        Navigation.NavigateTo(SafeReturn.Of(ReturnUrl));
        return Task.CompletedTask;
    }

    /// <summary>Makes the choice at the API and loads the next page fresh, so nothing of another stays drawn.</summary>
    private async Task OpenAsync(TenantChoice choice)
    {
        _opening = choice.Id;
        _notice = null;
        try
        {
            await Api.ChooseTenantAsync(new ChooseTenantBody(choice.Id));
            Navigation.NavigateTo(SafeReturn.Of(ReturnUrl), forceLoad: true);
            return;
        }
        catch (AccountApiException ex) when (ex.Status == HttpStatusCode.NotFound)
        {
            await ReadAfterOneWentAsync();
        }
        catch (AccountApiException ex) when (ex.Status == HttpStatusCode.Unauthorized)
        {
            GoToSignIn();
        }
        catch (Exception ex) when (ex is AccountApiException or HttpRequestException)
        {
            _notice = AccountText.SomethingWentWrong;
            // The only one has no row yet, and gets one to try again with.
            _choices ??= [choice];
        }

        _opening = null;
    }

    /// <summary>Reads the list again, says one is gone, and picks none of what is left for them.</summary>
    private async Task ReadAfterOneWentAsync()
    {
        if (await ReadAsync() is not { } choices) return;

        Show(choices);
        if (choices is []) return;

        _notice = Words.TakenAway;
        _focusFirst = true;
    }

    private void GoToSignIn() => Navigation.NavigateTo($"{AccountPages.Login}?returnUrl={Address}");

    private async Task SignOutAsync()
    {
        try
        {
            await Api.LogoutAsync();
        }
        catch (Exception ex) when (ex is AccountApiException or HttpRequestException)
        {
            _notice = AccountText.SomethingWentWrong;
            return;
        }

        State.Clear();
        Navigation.NavigateTo(AccountPages.Login, forceLoad: true);
    }
}
