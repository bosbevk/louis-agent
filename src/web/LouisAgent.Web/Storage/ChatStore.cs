using System.Text.Json;
using LouisAgent.Web.Chats;
using Microsoft.JSInterop;

namespace LouisAgent.Web.Storage;

/// <summary>Chats and settings saved in the browser's localStorage, so a reload keeps the conversation.</summary>
public sealed class ChatStore(IJSRuntime js, ChatSettings settings, string? chatsKey = null)
{
    private const string DefaultChatsKey = "louis-agent.chats";

    /// <summary>
    /// Where the chats are kept; a widget's store keeps its own list apart from the chat page's (F109.3).
    /// </summary>
    private readonly string _chatsKey = chatsKey ?? DefaultChatsKey;

    private const string ApiKeyKey = "louis-agent.apiKey";

    /// <summary>Where the admin's key is kept: the one thing a reset of this browser keeps (F153).</summary>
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
    /// page's parts that all start at once share one read and none goes on without the keys (FX266).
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
        settings.ApiKey = await js.InvokeAsync<string?>("localStorage.getItem", ApiKeyKey);
        settings.AdminKey = await js.InvokeAsync<string?>("localStorage.getItem", AdminKeyKey);
        string? json = await js.InvokeAsync<string?>("localStorage.getItem", _chatsKey);
        try
        {
            Chats = json is null ? [] : JsonSerializer.Deserialize<List<Chat>>(json, Json) ?? [];
        }
        catch (JsonException)
        {
            Chats = [];
        }

        Loaded = true;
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

    /// <summary>The admin portal's key, in its own entry: the chat's key is left as it is (F31).</summary>
    public async Task SaveAdminKeyAsync(string? adminKey)
    {
        settings.AdminKey = string.IsNullOrWhiteSpace(adminKey) ? null : adminKey.Trim();
        if (settings.AdminKey is null) await js.InvokeVoidAsync("localStorage.removeItem", AdminKeyKey);
        else await js.InvokeVoidAsync("localStorage.setItem", AdminKeyKey, settings.AdminKey);
        AdminKeySaved?.Invoke();
    }

    /// <summary>Keeps the chat's API key in this browser.</summary>
    public async Task SaveApiKeyAsync(string? apiKey)
    {
        settings.ApiKey = string.IsNullOrWhiteSpace(apiKey) ? null : apiKey.Trim();
        if (settings.ApiKey is null) await js.InvokeVoidAsync("localStorage.removeItem", ApiKeyKey);
        else await js.InvokeVoidAsync("localStorage.setItem", ApiKeyKey, settings.ApiKey);
    }
}
