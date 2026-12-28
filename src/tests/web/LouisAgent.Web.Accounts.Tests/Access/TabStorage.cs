using Microsoft.JSInterop;

namespace LouisAgent.Web.Accounts.Tests.Access;

/// <summary>
/// A tab's own storage and its browser's, which outlive the load of a page; one that is blocked refuses every call.
/// </summary>
internal sealed class TabStorage(bool isBlocked = false) : IJSRuntime
{
    /// <summary>What the tab keeps now.</summary>
    public Dictionary<string, string> Kept { get; } = [];

    public ValueTask<TValue> InvokeAsync<TValue>(string identifier, object?[]? args)
    {
        if (isBlocked) throw new JSException("The storage is blocked.");
        string key = (string)args![0]!;
        object? answer = null;
        switch (identifier)
        {
            case "sessionStorage.getItem":
                answer = Kept.GetValueOrDefault(key);
                break;
            case "sessionStorage.setItem":
                Kept[key] = (string)args[1]!;
                break;
            case "sessionStorage.removeItem" or "localStorage.removeItem":
                Kept.Remove(key);
                break;
        }

        return ValueTask.FromResult((TValue)answer!);
    }

    /// <summary>The note never sets a limit on a call of its own.</summary>
    public ValueTask<TValue> InvokeAsync<TValue>(string identifier, CancellationToken cancellationToken,
        object?[]? args) => throw new NotSupportedException();
}
