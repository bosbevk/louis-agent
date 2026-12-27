using LouisAgent.Web.Accounts.Client;
using LouisAgent.Web.Accounts.Client.Errors;
using LouisAgent.Web.Accounts.Client.TwoFactor;
using LouisAgent.Web.Accounts.Text;
using LouisAgent.Web.Controls.Fields;
using Microsoft.AspNetCore.Components;

namespace LouisAgent.Web.Accounts.Components;

/// <summary>
/// Sends the code that is left after a provider's sign-in, and once it passes reads who signed in. A refusal says why,
/// and the box stays for another try.
/// </summary>
public partial class ExternalCodeForm
{
    private string? _code;
    private bool _busy, _refused;
    private AccountErrorView _said = null!;
    private TextField _box = null!;

    [Inject] private AccountApi Api { get; set; } = null!;
    [Inject] private AccountState State { get; set; } = null!;
    [Inject] private AccountText Text { get; set; } = null!;

    /// <summary>Fires once the person is signed in and the state knows them.</summary>
    [Parameter]
    public EventCallback OnSignedIn { get; set; }

    /// <summary>Until a code is sent, the form says which one it wants.</summary>
    protected override void OnInitialized() => _said = new AccountErrorView(Text.RequiresTwoFactor, []);

    /// <summary>The step opens to be typed into, so the cursor starts in the box.</summary>
    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (firstRender) await _box.FocusAsync();
    }

    /// <summary>Sends the code; on a yes reads who signed in, on a no says why.</summary>
    private async Task SendAsync()
    {
        _busy = true;
        try
        {
            await Api.SignInWithCodeAsync(SecondStep.Of(_code ?? ""));
            State.Set(await Api.MeAsync());
            await OnSignedIn.InvokeAsync();
        }
        catch (Exception ex) when (ex is AccountApiException or HttpRequestException)
        {
            // An empty box is only asked for the code again, which is no failure.
            _said = AccountErrors.OfCode(ex, Text);
            _refused = ex is not AccountApiException { Problem.Detail: "RequiresTwoFactor" };
        }
        finally
        {
            _busy = false;
        }
    }
}
