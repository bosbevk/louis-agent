using Microsoft.JSInterop;

namespace LouisAgent.Web.Accounts.Tests.Access;

/// <summary>
/// A tab's own storage and its browser's, which outlive the load of a page; one that is blocked refuses every call.
/// </summary>
internal sealed class TabStorage(bool isBlocked = false) : IJSRuntime
{
    /// <summary>What the tab keeps now.</summary>
    public Dictionary<string, string> Kept { get; } = [];

    /// <summary>Whether this browser can do passkeys, and hands one over when asked.</summary>
    public bool HasPasskeys { get; init; }

    public ValueTask<TValue> InvokeAsync<TValue>(string identifier, object?[]? args)
    {
        if (isBlocked) throw new JSException("The storage is blocked.");
        // A call about an element, such as giving it the keyboard, has no key and no answer.
        string key = args![0] as string ?? "";
        object? answer = null;
        switch (identifier)
        {
            case "sessionStorage.getItem" or "localStorage.getItem":
                answer = Kept.GetValueOrDefault(key);
                break;
            case "sessionStorage.setItem" or "localStorage.setItem":
                Kept[key] = (string)args[1]!;
                break;
            case "sessionStorage.removeItem" or "localStorage.removeItem":
                Kept.Remove(key);
                break;
            case "import":
                answer = new QuietModule(HasPasskeys);
                break;
        }

        return ValueTask.FromResult((TValue)answer!);
    }

    /// <summary>The note never sets a limit on a call of its own.</summary>
    public ValueTask<TValue> InvokeAsync<TValue>(string identifier, CancellationToken cancellationToken,
        object?[]? args) => throw new NotSupportedException();

    /// <summary>A script a page loads, which answers with nothing but what a browser with passkeys says.</summary>
    private sealed class QuietModule(bool hasPasskeys) : IJSObjectReference
    {
        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, object?[]? args)
        {
            object? answer = identifier switch
            {
                "supported" when hasPasskeys => true,
                "create" or "get" when hasPasskeys => "credential",
                _ => default(TValue)
            };
            return ValueTask.FromResult((TValue)answer!);
        }

        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, CancellationToken cancellationToken,
            object?[]? args) => throw new NotSupportedException();

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }
}
