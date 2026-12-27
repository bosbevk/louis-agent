using LouisAgent.Accounts.Contracts;
using LouisAgent.Web.Accounts.Client;
using LouisAgent.Web.Accounts.Client.Errors;
using LouisAgent.Web.Accounts.Text;
using LouisAgent.Web.Controls.Forms;
using Microsoft.AspNetCore.Components;

namespace LouisAgent.Web.Accounts.Pages;

/// <summary>
/// Sets a new password with the mailed code: the two passwords must match here, Identity checks the code and its
/// rules, and what didn't pass is listed.
/// </summary>
public partial class ResetPasswordPage
{
    private string? _email, _code;
    private string _password = "", _again = "";
    private AccountErrorView? _error;
    private bool _busy, _done;

    [Inject] private AccountApi Api { get; set; } = null!;
    [Inject] private AccountText Text { get; set; } = null!;

    /// <summary>The way back, under the form.</summary>
    private IReadOnlyList<FormLink> BackToSignIn => AccountLinks.BackToSignIn(Text);

    /// <summary>The email the forgot page sent along, so it isn't typed twice.</summary>
    [Parameter, SupplyParameterFromQuery]
    public string? Email { get; set; }

    /// <summary>Fills an empty email box from the address.</summary>
    protected override void OnParametersSet()
    {
        if (string.IsNullOrEmpty(_email) && Email is not null) _email = Email;
    }

    /// <summary>Checks the passwords agree, then resets; a bad code or a weak password is listed.</summary>
    private async Task ResetAsync()
    {
        _error = null;
        if (_password != _again)
        {
            _error = new AccountErrorView(Text.PasswordsDiffer, []);
            return;
        }

        _busy = true;
        try
        {
            var body = new ResetPasswordBody(_email?.Trim() ?? "", _code?.Trim() ?? "", _password);
            await Api.ResetPasswordAsync(body);
            _done = true;
        }
        catch (Exception ex) when (ex is AccountApiException or HttpRequestException)
        {
            _error = AccountErrors.Of(ex, Text);
        }
        finally
        {
            _busy = false;
        }
    }
}
