using LouisAgent.Accounts.Contracts.Operators;
using LouisAgent.Web.Access;
using LouisAgent.Web.Accounts.Client;
using LouisAgent.Web.Accounts.Client.Tenants;
using LouisAgent.Web.Accounts.Pages.Tenants;
using LouisAgent.Web.Accounts.Text;
using Microsoft.AspNetCore.Components;

namespace LouisAgent.Web.Accounts.Access;

/// <summary>
/// The web's questions about access on a site with accounts, answered from what the API says of the person signed in.
/// Registered by <see cref="AccountServices.AddLouisAgentAccounts"/> in place of the answers without accounts.
/// </summary>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0147-one-account-many-tenants-the-host-names-the-product.md">ADR 0147: one account, many tenants</seealso>
public sealed class AccountAccess(
    AccountState state,
    OwnTenants tenants,
    TenantChangeNote note,
    AccountText text,
    NavigationManager navigation) : IAccountAccess
{
    /// <summary>The question to the API that is going, or the last one; none before the first.</summary>
    private Task<bool>? _asking;

    /// <inheritdoc />
    public bool IsChoiceGone { get; private set; }

    /// <inheritdoc />
    public async Task<bool> LeaveIfChoiceIsGoneAsync(bool wasSending)
    {
        bool wasInOne = state.Me?.TenantId is not null;
        if (!IsChoiceGone && !await AskWhetherGoneAsync()) return false;

        bool isFirst = !IsChoiceGone;
        IsChoiceGone = true;
        // Somebody who only came with none chosen lost nothing, and hears nothing of it.
        if (wasInOne || wasSending) await note.LeaveAsync(TenantChange.ByItself);
        // Loaded fresh and in this page's place, so nothing written or drawn here goes along or is gone back to.
        if (isFirst) navigation.NavigateTo(WhichOnePage.Address, forceLoad: true, replace: true);
        return true;
    }

    /// <inheritdoc />
    public async Task<bool> MaySeeHostAsync()
    {
        if (!state.Loaded && !await state.TryRefreshAsync()) return false;
        return !state.Enabled || state.Me?.Operator == OperatorState.Ready;
    }

    /// <inheritdoc />
    public async Task<string?> TakeArrivalNoticeAsync()
    {
        if (await note.TakeAsync() is not { } change) return null;

        await tenants.ReadAsync();
        if (tenants.CurrentName is not { } name) return null;
        return string.Format(change == TenantChange.ByItself ? text.SwitchedByItself : text.Switched, name);
    }

    /// <summary>Asks the API anew; calls refused together share one question.</summary>
    private Task<bool> AskWhetherGoneAsync()
    {
        if (_asking is not { IsCompleted: false }) _asking = IsGoneAsync();
        return _asking;
    }

    /// <summary>Signed in with none chosen; without an answer nothing is known, and they stay.</summary>
    private async Task<bool> IsGoneAsync() =>
        await state.TryRefreshAsync() && state.Me is { TenantId: null };
}
