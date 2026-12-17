using LouisAgent.Abstractions.Packs.Toolsets;
using LouisAgent.Core.Config.Limits;
using LouisAgent.Core.Mcp.Connecting;
using LouisAgent.Core.Mcp.Tools;
using Microsoft.Extensions.Logging;
using ModelContextProtocol.Protocol;

namespace LouisAgent.Core.Mcp.Listing;

/// <summary>
/// One server's place among the agent's toolsets: what its last list said, and the tools it last accepted. Any number
/// of chats read it at once, while the one loop that asks the server writes it.
/// </summary>
/// <remarks>
/// Proxy (Gang of Four): the toolsets are named before any server has answered, so this stands in for the server's
/// tools from the start and is filled when they come. Its state is replaced whole, so a reader gets the one before or
/// the one after, and needs no lock.
/// </remarks>
/// <param name="server">The server's name in the settings.</param>
/// <param name="settings">What a person set for it, read once here.</param>
/// <param name="connection">The way to it, for its tools to call through.</param>
/// <param name="turns">The host's limits of a turn, for its tools.</param>
/// <param name="clock">The clock that says when a list came.</param>
/// <param name="log">Where a person reads what became of the server and of its tools' calls.</param>
/// <seealso href="https://refactoring.guru/design-patterns/proxy">Refactoring.Guru: Proxy</seealso>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0028-packs-stay-convertible-to-mcp.md">ADR 0028: packs stay convertible to MCP</seealso>
internal sealed class ServerSlot(
    string server,
    McpServerOptions settings,
    ServerConnection connection,
    TurnLimits turns,
    TimeProvider clock,
    ILogger log)
{
    private readonly ServerListCheck _check = new(server, settings);
    private readonly bool _trusted = settings.Trusted;
    private readonly ServerSlotLog _log = new(server, log);
    private volatile ServerState _state = new ServerState.NotAnswered(server);

    /// <summary>Whether the last ask went unanswered, which only the loop that asks reads and writes.</summary>
    private bool _isSilent;

    /// <summary>Why the server's tools are off, a word about it while they stay, or nothing.</summary>
    public ToolsetReason? Reason => _state.Reason;

    /// <summary>
    /// The tools last accepted. Never none once the reason didn't say off, also when the next list is refused between
    /// the two reads.
    /// </summary>
    public IReadOnlyList<ServerTool> Tools => _state.Tools;

    /// <summary>The server gave this list, and gives itself this version.</summary>
    public void Take(IReadOnlyList<Tool> list, string? version)
    {
        ServerState before = _state;
        ServerToolsHash hash = _check.HashOf(list);
        string? refusal = _check.FindRefusal(list, hash);
        _state = refusal is null
            ? new ServerState.Accepted(ToolsOf(list), clock.GetUtcNow())
            : new ServerState.Refused(hash, refusal, before.Tools);

        if (_isSilent) _log.SayItAnswers();
        _isSilent = false;

        // The settings stay as they are, so a list with the hash of the one before is refused for the same reason.
        bool isToldAlready = before is ServerState.Refused earlier && earlier.Hash == hash;
        if (refusal is null && before is ServerState.Refused) _log.SayTheToolsAreAccepted();
        if (refusal is not null && !isToldAlready)
            _log.SayTheToolsAreRefused(refusal, version, _check.FindNamed(list));
    }

    /// <summary>
    /// The server gave no list, for this reason: accepted tools stay, and a refusal stays as it was. The host's own
    /// stop is no silence, so it never comes here.
    /// </summary>
    public void Missed(Exception why)
    {
        if (_state is ServerState.Accepted accepted)
            _state = new ServerState.Silent(server, accepted.Tools, accepted.AnsweredAt);

        if (!_isSilent) _log.SayItIsSilent();
        _isSilent = true;
        _log.SayWhy(why);
    }

    /// <summary>The named tools of this list as the agent has them.</summary>
    private IReadOnlyList<ServerTool> ToolsOf(IReadOnlyList<Tool> list) =>
        [.. _check.FindNamed(list).Select(tool => new ServerTool(server, tool, _trusted, connection, turns, log))];
}
