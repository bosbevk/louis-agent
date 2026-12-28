using LouisAgent.Accounts.Contracts.Operators;
using LouisAgent.Web.Access;
using LouisAgent.Web.Accounts.Client;
using LouisAgent.Web.Accounts.Client.Tenants;
using LouisAgent.Web.Accounts.Pages.Tenants;
using LouisAgent.Web.Accounts.Text;
using LouisAgent.Web.Storage;
using Microsoft.AspNetCore.Components;

namespace LouisAgent.Web.Accounts.Access;

/// <summary>
/// The web's questions about access on a site with accounts, answered from what the API says of the person signed in.
/// Registered by <see cref="AccountServices.AddLouisAgentAccounts"/> in place of the answers without accounts.
/// </summary>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0147-one-account-many-tenants-the-host-names-the-product.md">ADR 0147: one account, many tenants</seealso>
public sealed class AccountAccess : IAccountAccess
{
    private readonly AccountState _state;
    private readonly OwnTenants _tenants;
    private readonly TenantChangeNote _note;
    private readonly AccountText _text;
    private readonly ChatStore _store;
    private readonly NavigationManager _navigation;

    /// <summary>What was last told to stand between the person and the admin.</summary>
    private AdminDoor _toldDoor;

    /// <summary>Follows who is signed in from here on; the two live as long as each other.</summary>
    public AccountAccess(AccountState state, OwnTenants tenants, TenantChangeNote note, AccountText text,
        ChatStore store, NavigationManager navigation)
    {
        _state = state;
        _tenants = tenants;
        _note = note;
        _text = text;
        _store = store;
        _navigation = navigation;
        _toldDoor = AdminDoor;
        _state.Changed += TellOfTheDoor;
    }

    /// <inheritdoc />
    public bool IsChoiceGone { get; private set; }

    /// <inheritdoc />
    public async Task<bool> LeaveIfChoiceIsGoneAsync(bool wasSending)
    {
        bool wasInOne = _state.Me?.TenantId is not null;
        if (!IsChoiceGone && !await IsGoneAsync()) return false;

        bool isFirst = !IsChoiceGone;
        IsChoiceGone = true;
        // Somebody who only came with none chosen lost nothing, and hears nothing of it.
        if (wasInOne || wasSending) await _note.LeaveAsync(TenantChange.ByItself);
        // Loaded fresh and in this page's place, so nothing written or drawn here goes along or is gone back to.
        if (isFirst) _navigation.NavigateTo(WhichOnePage.Address, forceLoad: true, replace: true);
        return true;
    }

    /// <inheritdoc />
    public async Task<bool> MaySeeHostAsync() => await ReadAdminDoorAsync() is AdminDoor.Key or AdminDoor.Open;

    /// <inheritdoc />
    public AdminDoor AdminDoor => _state switch
    {
        { Loaded: false } => AdminDoor.NotKnown,
        { Enabled: false } => AdminDoor.Key,
        { Me.Operator: OperatorState.Ready } => AdminDoor.Open,
        { Me.Operator: OperatorState.SecondStepNeeded } => AdminDoor.SecondStep,
        _ => AdminDoor.NotThere
    };

    /// <inheritdoc />
    public event Action? AdminDoorChanged;

    /// <inheritdoc />
    public async Task<AdminDoor> ReadAdminDoorAsync()
    {
        if (!_state.Loaded) await _state.TryRefreshAsync();
        return AdminDoor;
    }

    /// <inheritdoc />
    public Task ReadAdminDoorAnewAsync() => _state.TryReadAnewAsync();

    /// <inheritdoc />
    public async Task<string?> TakeArrivalNoticeAsync()
    {
        // A landing page asks nothing else of the accounts, and an admin key kept from before goes once they are read.
        if (await _store.KeepsAdminKeyAsync()) await ReadAdminDoorAsync();
        if (await _note.TakeAsync() is not { } change) return null;

        await _tenants.ReadAsync();
        if (_tenants.CurrentName is not { } name) return null;
        return string.Format(change == TenantChange.ByItself ? _text.SwitchedByItself : _text.Switched, name);
    }

    /// <summary>Signed in with none chosen; without an answer nothing is known, and they stay.</summary>
    private async Task<bool> IsGoneAsync() =>
        await _state.TryRefreshAsync() && _state.Me is { TenantId: null };

    /// <summary>Says so when something else stands before the admin than was last told.</summary>
    private void TellOfTheDoor()
    {
        if (AdminDoor == _toldDoor) return;

        _toldDoor = AdminDoor;
        AdminDoorChanged?.Invoke();
    }
}
