using LouisAgent.Accounts.Contracts;
using LouisAgent.Accounts.Contracts.Operators;
using LouisAgent.Web.Accounts.Client;
using LouisAgent.Web.Accounts.Client.Errors;
using LouisAgent.Web.Accounts.Client.TwoFactor;
using LouisAgent.Web.Accounts.Text;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;

namespace LouisAgent.Web.Accounts.Components.Operators;

/// <summary>
/// Asks whoever runs the host for their second step; once it is given the admin opens by itself, since what stands
/// before it follows who is signed in.
/// </summary>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0147-one-account-many-tenants-the-host-names-the-product.md">ADR 0147: one account, many tenants</seealso>
public partial class OperatorSignIn
{
    private const string GuideLink =
        "https://github.com/bosbevk/louis-agent/blob/main/src/docs/guides/spawn-a-site.md#become-the-operator";

    private string _password = "";
    private string? _code;
    private bool _busy, _hasNoSecondStep, _isError;
    private bool? _mayChange;
    private AccountErrorView? _said;

    [Inject] private AccountApi Api { get; set; } = null!;
    [Inject] private AccountState State { get; set; } = null!;
    [Inject] private AccountText Text { get; set; } = null!;
    [Inject] private NavigationManager Navigation { get; set; } = null!;
    [Inject] private IServiceProvider Services { get; set; } = null!;

    private OperatorSignInWords Words => Services.GetService<OperatorSignInWords>() ?? new OperatorSignInWords();

    /// <summary>This page's address, for a provider to send the person back to.</summary>
    private string Here => Navigation.ToBaseRelativePath(Navigation.Uri);

    protected override async Task OnInitializedAsync() => _mayChange = await MayChangeAsync();

    /// <summary>
    /// Whether this sign-in may set a second step up: the API answers where the code stands only to one that may, as
    /// one with a recovery code is for a while.
    /// </summary>
    private async Task<bool> MayChangeAsync()
    {
        try
        {
            await Api.TwoFactorAsync(new TwoFactorBody());
            return true;
        }
        catch (Exception ex) when (AccountApi.IsNoAnswer(ex))
        {
            return false;
        }
    }

    /// <summary>Signs in again with the password and the code, and reads who that left signed in.</summary>
    private async Task SignInAsync()
    {
        _busy = true;
        _said = null;
        _hasNoSecondStep = false;
        try
        {
            await Api.LoginAsync(SecondStep.Of(State.Me!.Email, _password, _code ?? ""));
            _password = "";
            _code = null;
            await State.LoadAsync();
            await FollowSignInAsync();
        }
        catch (Exception ex) when (ex is AccountApiException or HttpRequestException)
        {
            _said = Refusal(ex);
            _isError = ex is not AccountApiException { Problem.Detail: "RequiresTwoFactor" };
        }
        finally
        {
            _busy = false;
        }
    }

    /// <summary>
    /// A sign-in that passed and still opens nothing used a recovery code, or the account has no second step.
    /// </summary>
    private async Task FollowSignInAsync()
    {
        if (State.Me?.Operator != OperatorState.SecondStepNeeded) return;

        _mayChange = await MayChangeAsync();
        _hasNoSecondStep = _mayChange is false;
    }

    private AccountErrorView Refusal(Exception failure) => failure switch
    {
        AccountApiException { Problem.Detail: "Failed" } => new AccountErrorView(Words.Failed, []),
        AccountApiException { Problem.Detail: "LockedOut" } => new AccountErrorView(Words.LockedOut, []),
        AccountApiException { Problem.Detail: "NotAllowed" } => new AccountErrorView(Words.NotAllowed, []),
        _ => AccountErrors.Of(failure, Text)
    };

    /// <summary>The new second step is set up, and is now the one to sign in with.</summary>
    private void SignInWithIt()
    {
        _mayChange = false;
        _said = null;
    }

    /// <summary>The time to set one up ran out: back to signing in.</summary>
    private void StartAgain()
    {
        _mayChange = false;
        _said = new AccountErrorView(Words.TooLate, []);
        _isError = true;
    }
}
