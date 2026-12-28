using LouisAgent.Web.Storage;
using Microsoft.JSInterop;

namespace LouisAgent.Web.Tests.Storage;

/// <summary>
/// Everyone who needs the saved keys waits for the one read of them (FX266). Every page and card asks the store
/// "loaded?" and loads when it isn't. The store said yes as soon as the first of them began, so on the admin's home
/// the cards after the first asked the API with no key, were refused, and the key was asked for though it was saved.
/// </summary>
public class ChatStoreLoadTests
{
    private const string AdminKey = "an-admin-key";

    /// <summary>
    /// A browser that answers a read of its storage only when the test lets it, as a real one is slow.
    /// </summary>
    /// <param name="answering">Done once every read waiting, and every later one, may answer.</param>
    private sealed class SlowStorage(Task answering) : IJSRuntime
    {
        /// <summary>How many times the admin key was read.</summary>
        public int AdminKeyReads { get; private set; }

        /// <summary>Waits to be let, then answers either key with that key and anything else with nothing.</summary>
        public async ValueTask<TValue> InvokeAsync<TValue>(string identifier, object?[]? args)
        {
            object? kept = (identifier, args) switch
            {
                ("localStorage.getItem", [ChatStore.AdminKeyKey]) => AdminKey,
                ("localStorage.getItem", [ChatStore.ApiKeyKey]) => "a-chat-key",
                _ => null
            };
            if (kept is AdminKey) AdminKeyReads++;
            await answering;
            return (TValue)kept!;
        }

        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, CancellationToken cancellationToken,
            object?[]? args) => throw new NotSupportedException();
    }

    /// <summary>What every page and card does before it asks the API: load the keys unless they are loaded.</summary>
    private static async Task<string?> KeyOnceLoadedAsync(ChatStore store, ChatSettings settings)
    {
        if (!store.Loaded) await store.LoadAsync();
        return settings.AdminKey;
    }

    /// <summary>While the first read is still going, a second caller waits for it too, and both get the key.</summary>
    [Test]
    public async Task TwoWhoAskAtOnce_BothWaitForTheOneRead_AndBothHaveTheKey()
    {
        var answer = new TaskCompletionSource();
        var browser = new SlowStorage(answer.Task);
        var settings = new ChatSettings();
        var store = new ChatStore(browser, settings);

        var first = KeyOnceLoadedAsync(store, settings);
        var second = KeyOnceLoadedAsync(store, settings);
        bool secondWentOnWithoutTheKey = second.IsCompleted;
        answer.SetResult();

        Assert.Multiple(async () =>
        {
            Assert.That(secondWentOnWithoutTheKey, Is.False, "the second caller waits for the read");
            Assert.That(await first, Is.EqualTo(AdminKey));
            Assert.That(await second, Is.EqualTo(AdminKey));
            Assert.That(browser.AdminKeyReads, Is.EqualTo(1), "the keys are read once");
            Assert.That(store.Loaded, Is.True);
        });
    }

    /// <summary>
    /// Keys taken away while the browser is being read, the admin's and the chat's, don't come back with that read, nor
    /// with another store's on the page. One typed after that is kept as ever.
    /// </summary>
    [Test]
    public async Task AKeyTakenAwayDuringARead_StaysAway_UntilOneIsTyped()
    {
        var answer = new TaskCompletionSource();
        var browser = new SlowStorage(answer.Task);
        var settings = new ChatSettings();
        var store = new ChatStore(browser, settings);
        var widgets = new ChatStore(browser, settings, "widget.chats");

        var reading = store.LoadAsync();
        var forgetting = store.ForgetKeysAsync();
        answer.SetResult();
        await Task.WhenAll(reading, forgetting);
        var afterTheRead = (settings.AdminKey, settings.ApiKey);
        await widgets.LoadAsync();
        var afterTheWidgets = (settings.AdminKey, settings.ApiKey);
        await store.SaveAdminKeyAsync(AdminKey);
        await store.LoadAsync();

        (string?, string?) none = (null, null);
        Assert.That((afterTheRead, afterTheWidgets, settings.AdminKey), Is.EqualTo((none, none, AdminKey)));
    }

    /// <summary>A load asked for after the keys were read reads them again, as a reset of the browser does.</summary>
    [Test]
    public async Task ALoadAfterTheKeysWereRead_ReadsThemAgain()
    {
        var browser = new SlowStorage(Task.CompletedTask);
        var store = new ChatStore(browser, new ChatSettings());

        await store.LoadAsync();
        await store.LoadAsync();

        Assert.That(browser.AdminKeyReads, Is.EqualTo(2));
    }
}
