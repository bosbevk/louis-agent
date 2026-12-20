using LouisAgent.Abstractions.Packs;
using LouisAgent.Abstractions.Packs.Toolsets;
using LouisAgent.Core.Mcp.Listing;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.FileProviders;

namespace LouisAgent.Core.Mcp;

/// <summary>
/// The servers a host names, as one pack: a toolset for each, under the server's name, its tools known by name from
/// the settings alone. Until the host asks its servers, each of them is off and says so.
/// </summary>
/// <remarks>
/// Proxy (Gang of Four): the catalogue is built as the host is composed, before there is a log, a limit or an answer
/// to make a server's slot with, so the toolsets stand in for the slots and reach them once they are served.
/// </remarks>
/// <seealso href="https://refactoring.guru/design-patterns/proxy">Refactoring.Guru: Proxy</seealso>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0028-packs-stay-convertible-to-mcp.md">ADR 0028: packs stay convertible to MCP</seealso>
internal sealed class McpServersPack : IAgentPack
{
    /// <summary>What every server's toolset is, beside its name.</summary>
    private const string Description = "The tools of the MCP server the settings give this name";

    /// <summary>
    /// The prompts of a pack that has none, one for the process, since the prompts' reader takes a new one only
    /// before its first read.
    /// </summary>
    private static readonly IFileProvider NoPrompts = new NullFileProvider();

    private volatile IReadOnlyDictionary<string, ServerSlot>? _slots;

    /// <summary>Names a toolset for each of these servers.</summary>
    public McpServersPack(McpServersOptions servers) =>
        Toolsets = [.. servers.Servers.Select(server => ToolsetOf(server.Key, server.Value))];

    /// <inheritdoc />
    public string Name => "mcp-servers";

    /// <inheritdoc />
    public IReadOnlyList<PackToolset> Toolsets { get; }

    /// <inheritdoc />
    public IFileProvider Prompts => NoPrompts;

    /// <inheritdoc />
    public IReadOnlyList<string> Requires => [];

    /// <summary>From now on each toolset is what the slot of its server says.</summary>
    /// <param name="slots">A slot for every server, by its name.</param>
    public void Serve(IReadOnlyDictionary<string, ServerSlot> slots) => _slots = slots;

    /// <summary>
    /// One server as a toolset. Nobody vouches that its calls can run at once, so it isn't marked safe for that.
    /// </summary>
    private PackToolset ToolsetOf(string server, McpServerOptions settings) =>
        new(server, Description, settings.Skill, MissingSettings: _ => [], CreateTools: _ => ToolsOf(server),
            ToolNames: [.. NamesOf(server, settings)],
            Reason: _ => ReasonOf(server));

    /// <summary>
    /// The names of the tools this server has: those the settings name, and its link reader when it reads links.
    /// </summary>
    private static IEnumerable<string> NamesOf(string server, McpServerOptions settings)
    {
        var named = settings.Tools.Select(tool => ServerToolName.Of(server, tool));
        return settings.ReadsLinks ? named.Append(ServerToolName.LinkReaderOf(server)) : named;
    }

    /// <summary>Why this server is off, a word about it while it stays, or nothing.</summary>
    private ToolsetReason? ReasonOf(string server) =>
        _slots is { } slots ? slots[server].Reason : new ServerState.NotAnswered(server).Reason;

    /// <summary>The tools this server was last accepted with, its link reader among them when it reads links.</summary>
    private IReadOnlyList<AIFunction> ToolsOf(string server) => _slots is { } slots ? slots[server].Tools : [];
}
