using LouisAgent.Accounts.Contracts;
using LouisAgent.Web.Storage;

namespace LouisAgent.Web.Accounts.Client;

/// <summary>
/// Who is signed in, as the app knows it: read once from the API, kept here, and announced when it changes, so the
/// menu, the pages and the auth state draw the same person. Null is a guest; whether the instance has accounts at
/// all is read with it.
/// </summary>
/// <remarks>
/// A scoped state with a <c>Changed</c> event, the way the chat's states work (the Razor rule: change travels through
/// a state's event, and a page never keeps its own copy). As every way to learn of accounts ends here, this is also
/// where the keys kept from before them leave the browser.
/// </remarks>
public sealed class AccountState(AccountApi api, ChatStore store)
{
    /// <summary>The read that is going, or the last one; none before the first.</summary>
    private Task<bool>? _refreshing;

    /// <summary>How many reads were begun and people set, each of which has its number.</summary>
    private int _begun;

    /// <summary>The number of what is kept now, so the answer to an older read is let go.</summary>
    private int _kept;

    /// <summary>The signed-in person, or null for a guest.</summary>
    public AccountInfo? Me { get; private set; }

    /// <summary>Whether the API has accounts at all; false on an instance with no database.</summary>
    public bool Enabled { get; private set; }

    /// <summary>
    /// Whether what is kept here is what the API last said; not before the first answer, or after a read without one.
    /// </summary>
    public bool Loaded { get; private set; }

    public bool SignedIn => Me is not null;

    /// <summary>
    /// Fires after the person changed (signed in, signed out, or the profile edited), and once they aren't known.
    /// </summary>
    public event Action? Changed;

    /// <summary>
    /// Reads anew whether there are accounts and who is signed in. Without an answer nothing is known
    /// (<see cref="Loaded"/>), and a page goes on as for a guest.
    /// </summary>
    public Task LoadAsync() => ReadAsync(isWhole: true);

    /// <summary>
    /// Reads the person anew, and says whether an answer came. Whoever asks while such a read is going waits for that
    /// one, and an instance found to have no accounts isn't asked again.
    /// </summary>
    public Task<bool> TryRefreshAsync() =>
        this is { Loaded: true, Enabled: false } ? Task.FromResult(true) : TryReadAnewAsync();

    /// <summary>
    /// As <see cref="TryRefreshAsync"/>, and an instance found to have no accounts is asked again, since a page can
    /// have been open from before it had them.
    /// </summary>
    public Task<bool> TryReadAnewAsync()
    {
        if (_refreshing is not { IsCompleted: false }) _refreshing = ReadAsync(isWhole: !Loaded || !Enabled);
        return _refreshing;
    }

    /// <summary>
    /// The person the API just answered with (a sign-in, a profile edit); with one there, the instance has accounts.
    /// </summary>
    public void Set(AccountInfo? me)
    {
        Enabled |= me is not null;
        if (Enabled) ForgetKeys();
        // Nobody signed in says nothing of whether there are accounts, so what wasn't known stays so.
        Keep(++_begun, me, isKnown: Loaded || Enabled);
    }

    /// <summary>Signed out, or the account deleted.</summary>
    public void Clear() => Set(null);

    /// <summary>
    /// One read, of whether there are accounts too when it is a whole one; whether what is kept is known after it.
    /// </summary>
    private async Task<bool> ReadAsync(bool isWhole)
    {
        int number = ++_begun;
        try
        {
            bool enabled = isWhole ? await api.EnabledAsync() : Enabled;
            if (enabled) ForgetKeys();
            var me = enabled ? await api.MeAsync() : null;
            // An older answer is let go, and one that there are still no accounts changes nothing.
            if (number < _kept || (!enabled && this is { Loaded: true, Enabled: false })) return Loaded;

            Enabled = enabled;
            Keep(number, me, isKnown: true);
        }
        catch (Exception ex) when (AccountApi.IsNoAnswer(ex))
        {
            // Told only when something was known, since whoever is told may ask again at once.
            if (number > _kept && Loaded) Keep(number, Me, isKnown: false);
        }

        return Loaded;
    }

    /// <summary>
    /// There are accounts, and a sign-in opens the chat and the admin with them, so the keys kept from before have no
    /// more use here.
    /// </summary>
    private void ForgetKeys()
    {
        // This page lets go of them at once, and nothing here waits for the browser to take them out of its storage.
        _ = store.ForgetKeysAsync();
    }

    /// <summary>Keeps this person, as what was read or set under this number, and tells everybody.</summary>
    private void Keep(int number, AccountInfo? me, bool isKnown)
    {
        _kept = number;
        Me = me;
        Loaded = isKnown;
        Changed?.Invoke();
    }
}
