using LouisAgent.Abstractions.Packs.Toolsets;
using LouisAgent.Core.Config.Limits;
using LouisAgent.Core.Mcp.Connecting;
using LouisAgent.Core.Mcp.Connecting.Acceptance;
using LouisAgent.Core.Mcp.Connecting.Checks;
using LouisAgent.Core.Mcp.Links;
using LouisAgent.Core.Mcp.Tools;
using LouisAgent.Core.Sessions.Files;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging;
using ModelContextProtocol.Protocol;

namespace LouisAgent.Core.Mcp.Listing;

/// <summary>
/// One server's place among the agent's toolsets: what its last list said, and the tools it last accepted. Once the
/// last list is refused, no call of those tools leaves, from any chat.
/// </summary>
/// <remarks>
/// Proxy (Gang of Four): the toolsets are named before any server has answered, so this stands in for the server's
/// tools from the start and is filled when they come. Its state is replaced whole, so a reader gets the one before or
/// the one after, and needs no lock.
/// </remarks>
/// <param name="server">The server's name in the settings.</param>
/// <param name="settings">What a person set for it, read once here.</param>
/// <param name="connection">The way to it, for its tools to call through.</param>
/// <param name="limits">The host's limits on servers, of which how many links a chat keeps and for how long.</param>
/// <param name="turns">The host's limits of a turn, for its tools.</param>
/// <param name="clock">The clock that says when a list came.</param>
/// <param name="log">Where a person reads what became of the server and of its tools' calls.</param>
/// <seealso href="https://refactoring.guru/design-patterns/proxy">Refactoring.Guru: Proxy</seealso>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0028-packs-stay-convertible-to-mcp.md">ADR 0028: packs stay convertible to MCP</seealso>
internal sealed class ServerSlot(
    string server,
    McpServerOptions settings,
    ServerConnection connection,
    McpServerLimits limits,
    TurnLimits turns,
    TimeProvider clock,
    ILogger log) : IToolsAcceptance
{
    private readonly ServerListCheck _check = new(server, settings);
    private readonly bool _trusted = settings.Trusted;
    private readonly ServerSlotLog _log = new(server, log);

    /// <summary>Where each chat's links of the server are kept, when its settings say it reads them.</summary>
    private readonly ServerLinkBook? _links = settings.ReadsLinks ? new ServerLinkBook(server, limits, clock) : null;

    /// <summary>
    /// Guards what is made of the news, which a call that opened a client brings as well as the host's own ask.
    /// </summary>
    private readonly Lock _news = new();

    /// <summary>What the last list said: written under the lock, and read without it.</summary>
    private volatile ServerState _state = new ServerState.NotAnswered(server);

    /// <summary>Whether the last ask went unanswered, read and written under the lock.</summary>
    private bool _isSilent;

    /// <summary>The words of the check's ending last told while silent, or none, read and written under the lock.</summary>
    private string? _toldEnding;

    /// <summary>Why the server's tools are off, a word about it while they stay, or nothing.</summary>
    public ToolsetReason? Reason => _state.Reason;

    /// <summary>
    /// The tools last accepted. Never none once the reason didn't say off, also when the next list is refused between
    /// the two reads.
    /// </summary>
    public IReadOnlyList<AIFunction> Tools => _state.Tools;

    /// <inheritdoc />
    public void Take(IReadOnlyList<Tool> list, string? version)
    {
        // Both rest on the list and the settings alone, so they are worked out before the lock.
        ServerToolsHash hash = _check.HashOf(list);
        string? refusal = _check.FindRefusal(list, hash);

        // Told inside the lock too, so the same news is told once and the log has the news in the order it came.
        lock (_news)
        {
            ServerState before = _state;
            _state = refusal is null
                ? new ServerState.Accepted(ToolsOf(list), clock.GetUtcNow())
                : new ServerState.Refused(hash, refusal, before.Tools);

            if (_isSilent) _log.SayItAnswers();
            _isSilent = false;
            _toldEnding = null;

            // The settings stay as they are, so a list with the hash of the one before is refused for the same reason.
            bool isToldAlready = before is ServerState.Refused earlier && earlier.Hash == hash;
            if (refusal is null && before is ServerState.Refused) _log.SayTheToolsAreAccepted();
            if (refusal is not null && !isToldAlready)
                _log.SayTheToolsAreRefused(refusal, version, _check.FindNamed(list));
        }
    }

    /// <inheritdoc />
    public void ThrowIfRefused()
    {
        if (_state is ServerState.Refused) throw new ToolsNotAcceptedException(server);
    }

    /// <summary>
    /// The server gave no list, for this reason: accepted tools stay, and a refusal stays as it was. The host's own
    /// stop is no silence, so it never comes here.
    /// </summary>
    public void Missed(Exception why)
    {
        // A check's own ending is told in its own words, which hold no address and no token, and nothing else of it.
        string? ending = why is CertificateNotApprovedException or TokenNotGivenException or TokenRefusedException
            ? why.Message
            : null;

        lock (_news)
        {
            // A refused list stays refused; a key that isn't approved is off in a state of its own.
            if (why is CertificateNotApprovedException && _state is not ServerState.Refused)
                _state = new ServerState.CertificateNotApproved(why.Message, _state.Tools);
            else if (_state is ServerState.Accepted accepted)
                _state = new ServerState.Silent(server, accepted.Tools, accepted.AnsweredAt);

            if (ending is null) SayAnyOtherSilence(why);
            else if (!_isSilent || ending != _toldEnding) _log.SayItWasStopped(ending);

            _toldEnding = ending;
            _isSilent = true;
        }
    }

    /// <summary>A silence that no check caused: told once, with the failure for a developer.</summary>
    private void SayAnyOtherSilence(Exception why)
    {
        if (!_isSilent) _log.SayItIsSilent();
        _log.SayWhy(why);
    }

    /// <summary>
    /// The named tools of this list as the agent has them, and after them the link reader when the server reads links.
    /// </summary>
    private IReadOnlyList<AIFunction> ToolsOf(IReadOnlyList<Tool> list)
    {
        List<AIFunction> tools =
        [
            .. _check.FindNamed(list).Select(tool =>
                new ServerTool(server, tool, _trusted, connection, this, turns, log)
                {
                    Links = _links,
                    Files = TurnSessionFiles.Instance,
                })
        ];
        if (_links is not null)
            tools.Add(
                new LinkReader(server, _links, connection, this, limits, _trusted, TurnSessionFiles.Instance, log));
        return tools;
    }
}
