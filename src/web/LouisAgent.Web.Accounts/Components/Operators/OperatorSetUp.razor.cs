using LouisAgent.Accounts.Contracts;
using LouisAgent.Accounts.Contracts.Refusals;
using LouisAgent.Web.Accounts.Client;
using LouisAgent.Web.Accounts.Text;
using Microsoft.AspNetCore.Components;

namespace LouisAgent.Web.Accounts.Components.Operators;

/// <summary>
/// Sets a new second step up, one way or the other, and says when the time to do it has run out.
/// </summary>
public partial class OperatorSetUp
{
    private SecondStepWay? _way;
    private bool _isDone;

    /// <summary>Which press of the app's button this is, so that each starts afresh.</summary>
    private int _appTries;

    [Inject] private AccountApi Api { get; set; } = null!;
    [Inject] private AccountText Text { get; set; } = null!;

    /// <summary>Who is setting it up.</summary>
    [Parameter, EditorRequired]
    public AccountInfo Me { get; set; } = null!;

    /// <summary>Told when the person goes on to sign in with what they set up.</summary>
    [Parameter]
    public EventCallback OnDone { get; set; }

    /// <summary>Told when the API no longer lets this sign-in set one up.</summary>
    [Parameter]
    public EventCallback OnTooLate { get; set; }

    /// <summary>
    /// The app's way, with a new key each time: the one before may not have arrived, or may count for nothing now.
    /// </summary>
    private void UseApp()
    {
        _way = SecondStepWay.App;
        _appTries++;
    }

    private void UsePasskey() => _way = SecondStepWay.Passkey;

    private void Done() => _isDone = true;

    /// <summary>
    /// A part failed: the time is over only where the API refuses this sign-in itself, never for a failure of the
    /// host's own.
    /// </summary>
    private async Task CheckTimeAsync()
    {
        try
        {
            await Api.TwoFactorAsync(new TwoFactorBody());
        }
        catch (AccountApiException ex) when (ex.Problem.Is(AccountRefusal.SecondStepNeeded))
        {
            await OnTooLate.InvokeAsync();
        }
        catch (Exception ex) when (AccountApi.IsNoAnswer(ex))
        {
            // The part has already said what went wrong.
        }
    }

    /// <summary>The kinds of second step an operator can set up.</summary>
    private enum SecondStepWay
    {
        App,
        Passkey
    }
}
