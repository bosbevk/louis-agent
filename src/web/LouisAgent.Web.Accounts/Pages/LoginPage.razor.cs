using LouisAgent.Accounts.Contracts;
using LouisAgent.Web.Accounts.Client;
using LouisAgent.Web.Accounts.Client.Navigation;
using LouisAgent.Web.Accounts.Pages.Tenants;
using LouisAgent.Web.Accounts.Text;
using Microsoft.AspNetCore.Components;

namespace LouisAgent.Web.Accounts.Pages;

/// <summary>
/// The sign-in page: once signed in, the person goes back to where they came from, if that's one of ours.
/// </summary>
public partial class LoginPage
{
    [Inject] private AccountState State { get; set; } = null!;
    [Inject] private AccountText Text { get; set; } = null!;
    [Inject] private NavigationManager Navigation { get; set; } = null!;

    /// <summary>The page to go back to after signing in (<c>?returnUrl=</c>), checked before it's followed.</summary>
    [Parameter, SupplyParameterFromQuery]
    public string? ReturnUrl { get; set; }

    /// <summary>Why a provider's sign-in stopped, when the API sent the browser here (<c>?failed=</c>).</summary>
    [Parameter, SupplyParameterFromQuery]
    public string? Failed { get; set; }

    /// <summary>Which provider it was (<c>?provider=</c>).</summary>
    [Parameter, SupplyParameterFromQuery]
    public string? Provider { get; set; }

    /// <summary>The step left after a provider's sign-in (<c>?step=</c>).</summary>
    [Parameter, SupplyParameterFromQuery]
    public string? Step { get; set; }

    /// <summary>Whether a provider's sign-in still waits for its code.</summary>
    private bool AsksForCode => Step == LoginQuery.StepCode;

    /// <summary>Someone already signed in has no business here, unless a sign-in still waits for its code.</summary>
    protected override async Task OnInitializedAsync()
    {
        if (!State.Loaded) await State.LoadAsync();
        if (State.SignedIn && !AsksForCode) GoOn();
    }

    /// <summary>The page that asks which tenant, keeping where the person was going.</summary>
    private string WhichOne => ReturnUrl is null
        ? WhichOnePage.Address
        : $"{WhichOnePage.Address}?returnUrl={Uri.EscapeDataString(ReturnUrl)}";

    /// <summary>
    /// Sends the person on to the page they came from, by way of picking a tenant when they are in none yet.
    /// </summary>
    private void GoOn() => Navigation.NavigateTo(State.Me is { TenantId: null } ? WhichOne : SafeReturn.Of(ReturnUrl));
}
