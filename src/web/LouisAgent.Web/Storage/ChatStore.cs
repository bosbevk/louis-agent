using System.Text.Json;
using LouisAgent.Web.Chats;
using Microsoft.JSInterop;

namespace LouisAgent.Web.Storage;

/// <summary>Chats and settings saved in the browser's localStorage, so a reload keeps the conversation.</summary>
public sealed class ChatStore(IJSRuntime js, ChatSettings settings, string? chatsKey = null)
{
    private const string DefaultChatsKey = "louis-agent.chats";

    /// <summary>
    /// Where the chats are kept; a widget's store keeps its own list apart from the chat page's.
    /// </summary>
    private readonly string _chatsKey = chatsKey ?? DefaultChatsKey;

    /// <summary>Where the chat's API key is kept.</summary>
    public const string ApiKeyKey = "louis-agent.apiKey";

    /// <summary>Where the admin's key is kept: the one thing a reset of this browser keeps.</summary>
    public const string AdminKeyKey = "louis-agent.adminKey";

    // localStorage holds ~5 MB per site; tool output is the bulk of a chat, so only its start is kept.
    private const int MaxStoredToolResultChars = 4_000;

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    /// <summary>The read of the browser that is going, or the last one; none before the first.</summary>
    private Task? _reading;

    public List<Chat> Chats { get; private set; } = [];

    /// <summary>Whether the chats and the keys have been read, so they can be used.</summary>
    public bool Loaded { get; private set; }

    /// <summary>The saved API key, for the settings field.</summary>
    public string? ApiKeyDraft => settings.ApiKey;

    /// <summary>
    /// Reads the chats and the keys this browser saved. Whoever asks while a read is going waits for that one, so a
    /// page's parts that all start at once share one read and none goes on without the keys.
    /// </summary>
    public Task LoadAsync()
    {
        if (_reading is { IsCompleted: false }) return _reading;

        _reading = ReadBrowserAsync();
        return _reading;
    }

    /// <summary>One read of the browser's storage; the store is loaded only once it is through.</summary>
    private async Task ReadBrowserAsync()
    {
        settings.ApiKey = await ReadAsync(ApiKeyKey);
        settings.AdminKey = await ReadAsync(AdminKeyKey);
        // Taken away before this read or during it, it stays away.
        if (settings.AreKeysForgotten) await ForgetKeysAsync();
        string? json = await ReadAsync(_chatsKey);
        try
        {
            Chats = json is null ? [] : JsonSerializer.Deserialize<List<Chat>>(json, Json) ?? [];
        }
        catch (JsonException)
        {
            Chats = [];
        }

        // A visitor's saved chat answers only to its secret, so its calls carry it once it is read back.
        foreach (var chat in Chats) settings.Secrets.Keep(chat.SessionId, chat.Secret);

        Loaded = true;
    }

    /// <summary>
    /// A new chat on a session just opened, first in the list, holding the secret its session answers to so it is
    /// saved with it.
    /// </summary>
    public Chat Open(string sessionId, string title)
    {
        var chat = new Chat
        {
            SessionId = sessionId,
            Secret = settings.Secrets.Of(sessionId),
            Title = title
        };
        Chats.Insert(0, chat);
        return chat;
    }

    /// <summary>The saved chat with this session, if there is one.</summary>
    public Chat? Find(string? sessionId) => Chats.FirstOrDefault(c => c.SessionId == sessionId);

    /// <summary>Saves the chats in this browser.</summary>
    public async Task SaveAsync()
    {
        foreach (var block in Chats.SelectMany(c => c.Turns).SelectMany(t => t.Blocks))
        {
            if (block.ToolResult is { Length: > MaxStoredToolResultChars } result)
                block.ToolResult = result[..MaxStoredToolResultChars] +
                                   $"\n... [{result.Length - MaxStoredToolResultChars:N0} more chars not saved]";
        }

        Chats = Chats.OrderByDescending(c => c.UpdatedAt).ToList();
        try
        {
            await js.InvokeVoidAsync("localStorage.setItem", _chatsKey, JsonSerializer.Serialize(Chats, Json));
        }
        catch (JSException)
        {
            // Storage full: drop the oldest chats until it fits.
            while (Chats.Count > 1)
            {
                Chats.RemoveAt(Chats.Count - 1);
                try
                {
                    await js.InvokeVoidAsync("localStorage.setItem", _chatsKey, JsonSerializer.Serialize(Chats, Json));
                    return;
                }
                catch (JSException)
                {
                }
            }
        }
    }

    /// <summary>A new admin key was saved, so what the old one couldn't read can be read again.</summary>
    public event Action? AdminKeySaved;

    /// <summary>The admin portal's key, in its own entry: the chat's key is left as it is.</summary>
    public async Task SaveAdminKeyAsync(string? adminKey)
    {
        settings.AdminKey = string.IsNullOrWhiteSpace(adminKey) ? null : adminKey.Trim();
        settings.AreKeysForgotten = false;
        await KeepAsync(AdminKeyKey, settings.AdminKey);
        AdminKeySaved?.Invoke();
    }

    /// <summary>
    /// Takes the admin's key and the chat's out of this browser, where a sign-in does what they did. A store that
    /// reads the browser after this doesn't bring them back.
    /// </summary>
    public async Task ForgetKeysAsync()
    {
        settings.AdminKey = null;
        settings.ApiKey = null;
        settings.AreKeysForgotten = true;
        await KeepAsync(AdminKeyKey, null);
        await KeepAsync(ApiKeyKey, null);
    }

    /// <summary>Whether this browser still keeps a key, the admin's or the chat's, also before the store was read.</summary>
    public async Task<bool> KeepsKeyAsync() =>
        settings.HasKey || !string.IsNullOrWhiteSpace(await ReadAsync(AdminKeyKey) ?? await ReadAsync(ApiKeyKey));

    /// <summary>Keeps the chat's API key in this browser.</summary>
    public async Task SaveApiKeyAsync(string? apiKey)
    {
        settings.ApiKey = string.IsNullOrWhiteSpace(apiKey) ? null : apiKey.Trim();
        await KeepAsync(ApiKeyKey, settings.ApiKey);
    }

    /// <summary>
    /// What this browser keeps under this key; nothing when it keeps nothing there, or its storage refuses to be
    /// read, as a private window's or a blocked one's does.
    /// </summary>
    private async Task<string?> ReadAsync(string key)
    {
        try
        {
            return await js.InvokeAsync<string?>("localStorage.getItem", key);
        }
        catch (JSException)
        {
            // The browser's refusal leaves the store as a first visit: nothing saved.
            return null;
        }
    }

    /// <summary>
    /// Keeps this value under this key in the browser, or takes the key away when there is none. A storage that
    /// refuses keeps nothing, and the value lives only for this visit.
    /// </summary>
    private async Task KeepAsync(string key, string? value)
    {
        try
        {
            if (value is null) await js.InvokeVoidAsync("localStorage.removeItem", key);
            else await js.InvokeVoidAsync("localStorage.setItem", key, value);
        }
        catch (JSException)
        {
            // The browser's refusal costs only the saving: the value stays in memory, in the settings.
        }
    }
}
