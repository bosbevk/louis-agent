using LouisAgent.Web.Storage;
using Microsoft.JSInterop;

namespace LouisAgent.Web.Tests.Storage;

/// <summary>
/// A browser that won't let its storage be used, as a private or a blocked window may, costs only the saving: the
/// store still loads, and a key given this visit is kept in memory.
/// </summary>
public class ChatStoreRefusalTests
{
    private const string AdminKey = "an-admin-key";
    private const string ApiKey = "an-api-key";

    /// <summary>A browser whose storage refuses every call.</summary>
    private sealed class RefusingStorage : IJSRuntime
    {
        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, object?[]? args) => Refused<TValue>();

        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, CancellationToken cancellationToken,
            object?[]? args) => Refused<TValue>();
    }

    /// <summary>
    /// The browser's refusal. It is the test's, not the browser's, so a call to it is no call into the browser.
    /// </summary>
    private static ValueTask<TValue> Refused<TValue>() =>
        ValueTask.FromException<TValue>(new JSException("The operation is insecure."));

    /// <summary>The store loads with no keys and no chats, and keys given this visit are kept in memory.</summary>
    [Test]
    public async Task AStorageThatRefuses_LeavesTheStoreLoaded_WithNothingSaved()
    {
        var settings = new ChatSettings();
        var store = new ChatStore(new RefusingStorage(), settings);

        await store.LoadAsync();
        await store.SaveAdminKeyAsync(AdminKey);
        await store.SaveApiKeyAsync(ApiKey);

        Assert.Multiple(() =>
        {
            Assert.That(store.Loaded, Is.True);
            Assert.That(store.Chats, Is.Empty);
            Assert.That(settings.AdminKey, Is.EqualTo(AdminKey));
            Assert.That(settings.ApiKey, Is.EqualTo(ApiKey));
        });
    }
}
