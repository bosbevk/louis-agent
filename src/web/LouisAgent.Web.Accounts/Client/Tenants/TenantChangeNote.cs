using LouisAgent.Choices;
using Microsoft.JSInterop;

namespace LouisAgent.Web.Accounts.Client.Tenants;

/// <summary>
/// The note one page leaves the next about a change of tenant, kept in the tab's own storage. It says how the change
/// happened and nothing else, no name and no id; a tab whose storage is blocked goes without.
/// </summary>
public sealed class TenantChangeNote(IJSRuntime js)
{
    /// <summary>Where the tab keeps it.</summary>
    private const string Key = "louis-agent.tenant-change";

    /// <summary>
    /// Leaves the note. The pick that follows a change that happened by itself doesn't write over it.
    /// </summary>
    public async Task LeaveAsync(TenantChange change)
    {
        if (await ReadAsync() == TenantChange.ByItself) return;
        try
        {
            await js.InvokeVoidAsync("sessionStorage.setItem", Key, change.Wire());
        }
        catch (JSException)
        {
            // The browser's refusal costs only the notice on the next page.
        }
    }

    /// <summary>What the note says, left where it is; none without one.</summary>
    public async Task<TenantChange?> ReadAsync()
    {
        try
        {
            string? kept = await js.InvokeAsync<string?>("sessionStorage.getItem", Key);
            return SettingChoice.TryParse(kept, out TenantChange? change) ? change : null;
        }
        catch (JSException)
        {
            // A storage that can't be read is a tab without a note.
            return null;
        }
    }

    /// <summary>What the note says, and takes it away, so it is said once.</summary>
    public async Task<TenantChange?> TakeAsync()
    {
        var change = await ReadAsync();
        if (change is not null) await ForgetAsync();
        return change;
    }

    /// <summary>Takes the note away, as somebody signs out.</summary>
    public async Task ForgetAsync()
    {
        try
        {
            await js.InvokeVoidAsync("sessionStorage.removeItem", Key);
        }
        catch (JSException)
        {
            // Nothing could be kept there either.
        }
    }
}
