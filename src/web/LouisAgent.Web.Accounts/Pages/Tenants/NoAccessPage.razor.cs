using System.Net;
using LouisAgent.Accounts.Contracts;
using LouisAgent.Accounts.Contracts.Tenants;
using LouisAgent.Web.Accounts.Client;
using LouisAgent.Web.Accounts.Client.Navigation;
using LouisAgent.Web.Accounts.Text;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;

namespace LouisAgent.Web.Accounts.Pages.Tenants;

/// <summary>
/// Tells somebody signed in that they have no access here yet, and reads their tenants again when asked: one given
/// meanwhile opens, and several are picked from.
/// </summary>
public partial class NoAccessPage
{
    public const string Address = "no-access";

    private string? _notice;
    private bool _checking, _failed;

    [Inject] private AccountApi Api { get; set; } = null!;
    [Inject] private AccountState State { get; set; } = null!;
    [Inject] private AccountText AccountText { get; set; } = null!;
    [Inject] private IServiceProvider Services { get; set; } = null!;
    [Inject] private NavigationManager Navigation { get; set; } = null!;

    private TenantWords Words => Services.GetService<TenantWords>() ?? new TenantWords();

    /// <summary>Reads who is signed in, afresh: somebody who is in a tenant has no business here.</summary>
    protected override async Task OnInitializedAsync()
    {
        await State.LoadAsync();
        if (!State.SignedIn) GoToSignIn();
        else if (State.Me!.TenantId is not null) Navigation.NavigateTo(SafeReturn.Home, replace: true);
    }

    private async Task TryAgainAsync()
    {
        _checking = true;
        Say(null);
        try
        {
            await LookAgainAsync();
        }
        catch (AccountApiException ex) when (ex.Status == HttpStatusCode.Unauthorized)
        {
            GoToSignIn();
        }
        catch (AccountApiException ex) when (ex.Status == HttpStatusCode.NotFound)
        {
            // Given and taken again between the two calls.
            Say(Words.StillNone);
        }
        catch (Exception ex) when (ex is AccountApiException or HttpRequestException)
        {
            Say(AccountText.SomethingWentWrong, failed: true);
        }
        finally
        {
            _checking = false;
        }
    }

    /// <summary>With one, it is chosen and loaded fresh; with several, they pick.</summary>
    private async Task LookAgainAsync()
    {
        var reply = await Api.ReadTenantsAsync();
        switch (reply.Tenants)
        {
            case []:
                Say(Words.StillNone);
                break;
            case [var only]:
                await Api.ChooseTenantAsync(new ChooseTenantBody(only.Id));
                Navigation.NavigateTo(SafeReturn.Home, forceLoad: true);
                break;
            default:
                Navigation.NavigateTo(WhichOnePage.Address);
                break;
        }
    }

    private void Say(string? notice, bool failed = false) => (_notice, _failed) = (notice, failed);

    private void GoToSignIn() => Navigation.NavigateTo($"{AccountPages.Login}?returnUrl={Address}");

    private async Task SignOutAsync()
    {
        try
        {
            await Api.LogoutAsync();
        }
        catch (Exception ex) when (ex is AccountApiException or HttpRequestException)
        {
            Say(AccountText.SomethingWentWrong, failed: true);
            return;
        }

        State.Clear();
        Navigation.NavigateTo(AccountPages.Login, forceLoad: true);
    }
}
