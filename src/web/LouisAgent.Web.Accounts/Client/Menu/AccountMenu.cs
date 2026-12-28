using LouisAgent.Accounts.Contracts;
using LouisAgent.Web.Access;
using LouisAgent.Web.Accounts.Client.Navigation;
using LouisAgent.Web.Accounts.Client.Tenants;
using LouisAgent.Web.Accounts.Text;
using LouisAgent.Web.Components.Chat.Header.Menu;
using Microsoft.AspNetCore.Components;

namespace LouisAgent.Web.Accounts.Client.Menu;

/// <summary>
/// The chat menu's view of accounts on a site that has them: who the state says is signed in, which of their tenants
/// they are in, whether they run the host, the site's words for the links, and sign out through the API. Registered by
/// <see cref="AccountServices.AddLouisAgentAccounts"/> in place of the menu's "no accounts".
/// </summary>
public sealed class AccountMenu(
    AccountState state,
    AccountApi api,
    OwnTenants tenants,
    TenantChangeNote note,
    IAccountAccess access,
    AccountText text,
    NavigationManager navigation) : IAccountMenu
{
    /// <summary>The profile, told that signing out didn't work.</summary>
    private const string NotSignedOut = AccountPages.Profile + "?failed=signout";

    public bool Enabled => state.Enabled;

    public bool SignedIn => state.SignedIn;

    public string? Name => state.Me?.DisplayName ?? state.Me?.Email;

    public string? Email => state.Me?.Email;

    public string? TenantName => tenants.CurrentName;

    public bool HasSeveralTenants => tenants.HasSeveral;

    /// <summary>Whoever runs the host sees it before their second step too, since the page asks for that.</summary>
    public bool ShowsAdmin => access.AdminDoor is AdminDoor.Key or AdminDoor.SecondStep or AdminDoor.Open;

    public string AdminLabel => text.Admin;

    public string? UsingNow => TenantName is { } name ? string.Format(text.UsingNow, name) : null;

    public string SignInLabel => text.SignIn;

    public string RegisterLabel => text.Register;

    public string SwitchLabel => text.SwitchTenant;

    /// <summary>The state's own event and the tenants', passed through.</summary>
    public event Action? Changed
    {
        add
        {
            state.Changed += value;
            tenants.Changed += value;
        }
        remove
        {
            state.Changed -= value;
            tenants.Changed -= value;
        }
    }

    public Task LoadAsync() => tenants.ReadAsync();

    /// <summary>
    /// Signs out at the API, forgets the person, and reloads the home page so nothing of theirs stays drawn. Without an
    /// answer they are still signed in, and since the menu has no place to say so the profile does.
    /// </summary>
    public async Task SignOutAsync()
    {
        try
        {
            await api.LogoutAsync();
        }
        catch (Exception ex) when (AccountApi.IsNoAnswer(ex))
        {
            navigation.NavigateTo(NotSignedOut);
            return;
        }

        await note.ForgetAsync();
        state.Clear();
        navigation.NavigateTo(SafeReturn.Home, forceLoad: true);
    }
}
