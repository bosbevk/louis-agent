using LouisAgent.Api.Endpoints.Routing;
using LouisAgent.Api.Sessions.Owners;
using LouisAgent.Api.Sessions.Streaming;
using LouisAgent.Core.Config.Models;
using LouisAgent.Core.Sessions;
using LouisAgent.Core.Sessions.Replay;
using LouisAgent.Core.Usage.Records;

namespace LouisAgent.Api.Sessions.Opening;

/// <summary>
/// What a session is asked to open with: its toolsets (none named: the default; empty: none), the tags its usage
/// carries, how deep it sits, its role or identity, the user's place, the pair it runs on (none: the host's own), a
/// lookup agent's one tool, the stream's format, a replay, who opened it, who it answers to besides the key (none:
/// the key alone) and whether it was asked for held to the default pair. A caller names only what it sets; the rest
/// is today's default.
/// </summary>
/// <remarks>
/// Fowler's <i>Introduce Parameter Object</i>: a dozen values, most of them optional, would travel as as many
/// parameters, so every call would have to know their order. One record carries them, and the session's opening
/// reads it.
/// </remarks>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0040-records-for-values-classes-for-things.md">ADR 0040: records for values, classes for things</seealso>
internal sealed record SessionRequest(
    IEnumerable<string>? Toolsets = null,
    UsageTags? Tags = null,
    int Depth = 0,
    string? Role = null,
    UserPlace? Place = null,
    ModelPair? Pair = null,
    string? Tool = null,
    StreamFormat Format = StreamFormat.Claude,
    SessionReplay? Replay = null,
    SessionOpener? Opener = null,
    string? Identity = null,
    ChatOwner? Owner = null)
{
    /// <summary>
    /// The caller asked for the session to run only on the host's default pair, and every agent it asks with it.
    /// </summary>
    public bool DefaultPairOnly { get; init; }

    /// <summary>
    /// Whether the session may run itself and the agents it asks only on the host's default pair: a visitor's, one
    /// that answers to someone besides the key, or one asked for so.
    /// </summary>
    public bool HeldToTheDefault =>
        DefaultPairOnly || Tags?.Service == OpenDoor.LedgerService || (Owner ?? ChatOwner.KeyOnly) != ChatOwner.KeyOnly;
}
