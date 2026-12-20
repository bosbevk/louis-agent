using System.Runtime.CompilerServices;
using LouisAgent.Core.Agent;

namespace LouisAgent.Core.Mcp.Links;

/// <summary>
/// One server's links, kept for each chat apart: a handle is found only in the chat its link was given in, and a
/// chat's links go when the chat does.
/// </summary>
/// <remarks>
/// A server's tools are shared by every chat of an engine, so what one chat was given is keyed by its
/// <see cref="ChatKey" /> in a <see cref="ConditionalWeakTable{TKey,TValue}" />, which drops a chat's entry once
/// nothing else holds the chat. Without it the links would be the host's, readable from any chat, and would outlive
/// every chat that got them.
/// </remarks>
/// <param name="server">The server's name, which its handles start with.</param>
/// <param name="limits">The host's limits, of which how many links a chat keeps and for how long.</param>
/// <param name="clock">The clock a link's time is kept and read on.</param>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0028-packs-stay-convertible-to-mcp.md">ADR 0028: packs stay convertible to MCP</seealso>
internal sealed class ServerLinkBook(string server, McpServerLimits limits, TimeProvider clock)
{
    private readonly ConditionalWeakTable<ChatKey, ChatLinks> _chats = new();

    /// <summary>Keeps a link the server gave this chat, under the chat's next handle.</summary>
    /// <param name="chat">The chat the link was given in.</param>
    /// <param name="uri">The address the server gave.</param>
    /// <param name="mimeType">The kind the server said it holds, when it said.</param>
    public ServerLink Keep(ChatKey chat, string uri, string? mimeType) => LinksOf(chat).Keep(uri, mimeType);

    /// <summary>The link this chat was given under this handle, if it is still kept.</summary>
    public ServerLink? Find(ChatKey chat, string handle) =>
        _chats.TryGetValue(chat, out ChatLinks? links) ? links.Find(handle) : null;

    /// <summary>The links of the chat whose turn is running; none outside a turn, where no chat could read one.</summary>
    public ChatLinks? LinksOfThisChat() => ChatKey.Current is { } chat ? LinksOf(chat) : null;

    /// <summary>This chat's links, a list of its own from its first.</summary>
    public ChatLinks LinksOf(ChatKey chat) =>
        // GetValue finds or adds in one step, so a chat's first two links kept at once land in one list.
        _chats.GetValue(chat, NewLinks);

    /// <summary>A chat's links before its first one.</summary>
    private ChatLinks NewLinks(ChatKey chat) => new(server, limits, clock);
}
