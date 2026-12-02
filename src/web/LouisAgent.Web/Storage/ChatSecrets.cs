namespace LouisAgent.Web.Storage;

/// <summary>
/// The secret each chat answers to, by its session, so a call to a chat carries its own and no other call carries
/// one; a chat opened with a key or by a signed-in person has none.
/// </summary>
/// <remarks>
/// A Registry (Fowler, PoEAA) the API's Gateway asks by the request's address, as it asks <see cref="ChatSettings"/>
/// for the key, so no call to a chat has to be handed the secret. It lives as long as the browser's app does.
/// </remarks>
/// <seealso href="https://martinfowler.com/eaaCatalog/registry.html">Fowler: Registry</seealso>
public sealed class ChatSecrets
{
    /// <summary>Where a chat's own routes start, its id the next part of the path.</summary>
    private const string ChatsPath = "v1/sessions/";

    private readonly Dictionary<string, string> _byChat = new(StringComparer.Ordinal);

    /// <summary>Keeps a chat's secret; a chat with none changes nothing.</summary>
    public void Keep(string sessionId, string? secret)
    {
        if (string.IsNullOrEmpty(secret)) return;
        _byChat[sessionId] = secret;
    }

    /// <summary>The secret a request to this address carries: its chat's, when the address is one chat's.</summary>
    public string? For(Uri? uri)
    {
        string path = ChatSettings.PathOf(uri).TrimStart('/');
        if (!path.StartsWith(ChatsPath, StringComparison.Ordinal)) return null;

        // The chat's id runs to the next part of the path or the query, and comes escaped as the address carries it.
        string rest = path[ChatsPath.Length..];
        int end = rest.IndexOfAny(['/', '?']);
        return Of(Uri.UnescapeDataString(end < 0 ? rest : rest[..end]));
    }

    /// <summary>The secret this chat answers to; none for a chat opened with a key or by a person.</summary>
    public string? Of(string sessionId) => _byChat.GetValueOrDefault(sessionId);
}
