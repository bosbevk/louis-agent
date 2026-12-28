using LouisAgent.Accounts.Contracts;
using LouisAgent.Web.Accounts.Client;
using LouisAgent.Web.Accounts.Text;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;

namespace LouisAgent.Web.Accounts.Components.Operators;

/// <summary>
/// Sets a new second step up, one way or the other, and says when the time to do it has run out.
/// </summary>
public partial class OperatorSetUp
{
    private SecondStepWay? _way;
    private bool _isDone;

    [Inject] private AccountApi Api { get; set; } = null!;
    [Inject] private AccountText Text { get; set; } = null!;
    [Inject] private IServiceProvider Services { get; set; } = null!;

    private OperatorSignInWords Words => Services.GetService<OperatorSignInWords>() ?? new OperatorSignInWords();

    /// <summary>Who is setting it up.</summary>
    [Parameter, EditorRequired]
    public AccountInfo Me { get; set; } = null!;

    /// <summary>Told when the person goes on to sign in with what they set up.</summary>
    [Parameter]
    public EventCallback OnDone { get; set; }

    /// <summary>Told when the API no longer lets this sign-in set one up.</summary>
    [Parameter]
    public EventCallback OnTooLate { get; set; }

    private void UseApp() => _way = SecondStepWay.App;

    private void UsePasskey() => _way = SecondStepWay.Passkey;

    private void Done() => _isDone = true;

    /// <summary>A part was refused, by a wrong code or since the time ran out, which the API tells apart.</summary>
    private async Task CheckTimeAsync()
    {
        try
        {
            await Api.TwoFactorAsync(new TwoFactorBody());
        }
        catch (AccountApiException)
        {
            await OnTooLate.InvokeAsync();
        }
        catch (HttpRequestException)
        {
            // The part has already said that the call didn't arrive.
        }
    }

    /// <summary>The kinds of second step an operator can set up.</summary>
    private enum SecondStepWay
    {
        App,
        Passkey
    }
}
