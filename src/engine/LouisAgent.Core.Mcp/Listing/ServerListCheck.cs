using LouisAgent.Abstractions.Messages;
using LouisAgent.Core.Mcp.Messages;
using LouisAgent.Core.Mcp.Messages.Holes.Listing.Reasons;
using ModelContextProtocol.Protocol;

namespace LouisAgent.Core.Mcp.Listing;

/// <summary>
/// Holds a server's list to what a person set: each named tool there once, and all of them the ones the hash was
/// copied for. What it says of a list names our own settings and never repeats the server.
/// </summary>
internal sealed class ServerListCheck(string server, McpServerOptions settings)
{
    /// <summary>The settings as the host started with them: they can't change under a slot that runs.</summary>
    private readonly string[] _named = [.. settings.Tools];

    private readonly string? _hash = settings.Hash;

    /// <summary>The hash of the named tools in this list, which is what a person would copy.</summary>
    public ServerToolsHash HashOf(IReadOnlyList<Tool> list) => ServerToolsHash.Of(list, _named);

    /// <summary>
    /// The named tools this list has exactly once, in the order the settings name them. One that is listed twice is
    /// left out, however many copies a server sends.
    /// </summary>
    public IReadOnlyList<Tool> FindNamed(IReadOnlyList<Tool> list) =>
    [
        .. _named.Select(name => list.Where(tool => tool.Name == name).ToArray())
            .Where(listed => listed.Length == 1)
            .Select(listed => listed[0]),
    ];

    /// <summary>What is wrong with this list and what to do about it, or nothing when it is the accepted one.</summary>
    /// <param name="list">The server's list.</param>
    /// <param name="hash">Its hash, as <see cref="HashOf"/> gives it.</param>
    public string? FindRefusal(IReadOnlyList<Tool> list, ServerToolsHash hash)
    {
        // The tools come first: a hash over a list that lacks one is nothing a person should copy.
        string[] missing = [.. _named.Where(name => list.All(tool => tool.Name != name))];
        if (missing.Length > 0)
        {
            var notListed = new ToolsNotListedHoles(KeyOf(nameof(settings.Tools)), string.Join(", ", missing), server);
            return MessageText.Format(McpServersErrorMessage.ToolsNotListed, notListed);
        }

        string[] doubled = [.. _named.Where(name => list.Count(tool => tool.Name == name) > 1)];
        if (doubled.Length > 0)
        {
            var listedTwice =
                new ToolsListedTwiceHoles(KeyOf(nameof(settings.Tools)), string.Join(", ", doubled), server);
            return MessageText.Format(McpServersErrorMessage.ToolsListedTwice, listedTwice);
        }

        if (_hash is null)
        {
            var notSet = new HashNotSetHoles(KeyOf(nameof(settings.Hash)), server, hash.Value);
            return MessageText.Format(McpServersErrorMessage.HashNotSet, notSet);
        }

        if (hash.Matches(_hash)) return null;

        var notMatched = new HashNotMatchedHoles(server, KeyOf(nameof(settings.Hash)), hash.Value);
        return MessageText.Format(McpServersErrorMessage.HashNotMatched, notMatched);
    }

    /// <summary>The key a person sets for one setting of this server.</summary>
    private string KeyOf(string setting) => McpServersOptions.KeyOf(server, setting);
}
