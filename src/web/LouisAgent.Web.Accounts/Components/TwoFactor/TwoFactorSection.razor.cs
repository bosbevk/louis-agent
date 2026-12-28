using LouisAgent.Accounts.Contracts;
using LouisAgent.Accounts.Contracts.TwoFactor;
using LouisAgent.Web.Accounts.Client;
using LouisAgent.Web.Accounts.Client.Errors;
using LouisAgent.Web.Accounts.Client.TwoFactor;
using LouisAgent.Web.Accounts.Text;
using LouisAgent.Web.Controls.Forms;
using Microsoft.AspNetCore.Components;

namespace LouisAgent.Web.Accounts.Components.TwoFactor;

/// <summary>
/// The profile's two-factor section over Identity's one route: an empty body reads the state, the app's first
/// code turns it on, and every change shows what the API answered (ADR 0042). A new app in an old one's place goes by
/// a proposal instead. The issuer in the app is the site's host, read from the address bar.
/// </summary>
public partial class TwoFactorSection
{
    private TwoFactorReply? _state;
    private string? _code;
    private AccountErrorView? _notice;
    private bool _busy, _isError;

    /// <summary>What the host sealed for a new app, to send back with its first code; kept nowhere else.</summary>
    private string? _proposal;

    [Inject] private AccountApi Api { get; set; } = null!;
    [Inject] private AccountText Text { get; set; } = null!;
    [Inject] private NavigationManager Navigation { get; set; } = null!;

    /// <summary>Who is signed in: the email goes in the app's label.</summary>
    [Parameter, EditorRequired]
    public AccountInfo Me { get; set; } = null!;

    /// <summary>
    /// Sets a new app up in the old one's place: the old app and codes stay until the new app's first code is right,
    /// which brings new recovery codes. The section then offers no other change.
    /// </summary>
    [Parameter]
    public bool IsStartingOver { get; set; }

    /// <summary>Told once the app's first code turned it on.</summary>
    [Parameter]
    public EventCallback OnTurnedOn { get; set; }

    /// <summary>Told when a change was refused or didn't arrive.</summary>
    [Parameter]
    public EventCallback OnFailed { get; set; }

    /// <summary>The site's name in the authenticator app.</summary>
    private string Issuer => new Uri(Navigation.BaseUri).Host;

    /// <summary>The app's key, written in groups to type by hand, as its one line.</summary>
    private IReadOnlyList<string> KeyLines => [OtpAuth.Readable(_state!.SharedKey)];

    /// <summary>The link that opens the key in the person's authenticator app.</summary>
    private IReadOnlyList<FormLink> OpenInApp =>
        [new(Text.OpenInApp, OtpAuth.Link(Issuer, Me.Email, _state!.SharedKey))];

    /// <summary>Reads where two-factor stands, or asks for a key for a new app.</summary>
    protected override Task OnInitializedAsync() =>
        SendAsync(IsStartingOver ? ProposeAsync() : Api.TwoFactorAsync(new TwoFactorBody()), null);

    /// <summary>A new app's key, drawn as two-factor still to be turned on; the account is left as it was.</summary>
    private async Task<TwoFactorReply> ProposeAsync()
    {
        var proposed = await Api.ProposeAuthenticatorAsync();
        _proposal = proposed.Proposal;
        return new TwoFactorReply(proposed.SharedKey, 0, null, false, false);
    }

    /// <summary>Turns it on with the code from the app.</summary>
    private async Task TurnOnAsync()
    {
        string code = _code?.Trim() ?? "";
        await SendAsync(_proposal is { } proposal
            ? Api.ConfirmAuthenticatorAsync(new ConfirmAuthenticatorBody(proposal, code))
            : Api.TwoFactorAsync(new TwoFactorBody(Enable: true, TwoFactorCode: code)), Text.TwoFactorOn);
        if (_state is { IsTwoFactorEnabled: true }) await OnTurnedOn.InvokeAsync();
    }

    /// <summary>Turns it off, and asks for a new key in the same call.</summary>
    private Task TurnOffAsync() => SendAsync(
        Api.TwoFactorAsync(new TwoFactorBody(Enable: false, ResetSharedKey: true)), Text.TwoFactorOff);

    /// <summary>Asks for a new set of recovery codes.</summary>
    private Task NewCodesAsync() =>
        SendAsync(Api.TwoFactorAsync(new TwoFactorBody(ResetRecoveryCodes: true)), null);

    /// <summary>One wait for every change: the reply is the new state, and the line to say when it worked.</summary>
    private async Task SendAsync(Task<TwoFactorReply> call, string? done)
    {
        _busy = true;
        _notice = null;
        try
        {
            _state = await call;
            _code = null;
            _notice = done is null ? null : new AccountErrorView(done, []);
            _isError = false;
        }
        catch (Exception ex) when (AccountApi.IsNoAnswer(ex))
        {
            _notice = AccountErrors.Of(ex, Text);
            _isError = true;
            await OnFailed.InvokeAsync();
        }
        finally
        {
            _busy = false;
        }
    }
}
