using LouisAgent.Accounts.Contracts.Tenants;

namespace LouisAgent.Web.Accounts.Client.Tenants;

/// <summary>
/// The signed-in person's own tenants, read once for each person who signs in: the name of the one they are in, and
/// whether there are more. It says nothing before a read, after one that failed, or of anybody but the person here now.
/// </summary>
public sealed class OwnTenants(AccountState state, AccountApi api)
{
    private IReadOnlyList<TenantChoice> _read = [];

    /// <summary>The person they were read for.</summary>
    private string? _readFor;

    /// <summary>The read that is going, or the last one; none before the first.</summary>
    private Task? _reading;

    /// <summary>Raised once they were read.</summary>
    public event Action? Changed;

    private IReadOnlyList<TenantChoice> Own => state.Me is { } me && me.UserId == _readFor ? _read : [];

    /// <summary>The name of the one the person is in now, as the API marks it; none when it isn't known.</summary>
    public string? CurrentName =>
        state.Me?.TenantId is null ? null : Own.FirstOrDefault(tenant => tenant.Chosen)?.Name;

    /// <summary>Whether there is another one to go to.</summary>
    public bool HasSeveral => Own.Count > 1;

    /// <summary>
    /// Reads them once for the person signed in, and who that is first when it isn't known yet. Whoever asks while a
    /// read is going waits for that one.
    /// </summary>
    public Task ReadAsync()
    {
        if (_reading is not { IsCompleted: false }) _reading = ReadOnceAsync();
        return _reading;
    }

    private async Task ReadOnceAsync()
    {
        if (!state.Loaded && !await state.TryRefreshAsync()) return;
        if (state.Me is not { } me || me.UserId == _readFor) return;

        try
        {
            _read = (await api.ReadTenantsAsync()).Tenants;
            _readFor = me.UserId;
        }
        catch (Exception ex) when (AccountApi.IsNoAnswer(ex))
        {
            // Nothing is shown of them, and the next part that asks tries again.
            return;
        }

        Changed?.Invoke();
    }
}
