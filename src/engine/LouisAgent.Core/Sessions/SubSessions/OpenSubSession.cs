using LouisAgent.Core.Config.Models;
using LouisAgent.Core.Delegation.Addresses;

namespace LouisAgent.Core.Sessions.SubSessions;

/// <summary>
/// A sub-session a chat keeps open for a follow-up: where it is, what it was opened with, and how to close it.
/// <paramref name="Close"/> is the tool's own delete, so the registry that holds the entry never speaks HTTP.
/// </summary>
/// <param name="Peer">The peer's base URI.</param>
/// <param name="SessionId">The session's id on the peer; never shown to the model (it uses the handle).</param>
/// <param name="Agent">The peer's name in Agent:AgentPeers.</param>
/// <param name="Toolsets">The toolsets it was opened with.</param>
/// <param name="Role">Its role: the one passed, or the one the peer derived; null when the peer didn't say.</param>
/// <param name="Close">Deletes it on the peer; never throws.</param>
public sealed record OpenSubSession(
    Uri Peer,
    string SessionId,
    string Agent,
    IReadOnlyList<string> Toolsets,
    string? Role,
    Func<Task> Close)
{
    /// <summary>The chat's name for it (<c>sub-1</c>), given by the registry when it is added.</summary>
    public string Handle { get; init; } = "";

    /// <summary>A lookup agent's kind: <c>AskAgent</c> never keeps one, so nothing continues it.</summary>
    public const string LookupKind = "lookup";

    /// <summary>An asked agent's kind: what <c>AskAgent</c> keeps, by its address.</summary>
    public const string AgentKind = "agent";

    /// <summary>The address an asked agent was opened for; none for a lookup agent.</summary>
    public AgentAddress? Address { get; init; }

    /// <summary>
    /// How many times it had been asked, by this chat or anyone else, when this chat last saw its work: what tells
    /// whether someone talked to it since.
    /// </summary>
    public int SeenAsks { get; init; }

    /// <summary>What it has done in this chat so far, every reply's events in order.</summary>
    public AgentWork Work { get; init; } = AgentWork.None;

    /// <summary>What was kept: <see cref="AgentKind"/> or <see cref="LookupKind"/>.</summary>
    public string Kind { get; init; } = AgentKind;

    /// <summary>
    /// A lookup agent's model, as <c>Agent:LookupLlms</c> named it; null for an asked agent or the instance's own
    /// model.
    /// </summary>
    public string? Llm { get; init; }

    /// <summary>
    /// The model and effort an asked agent was opened on, which its conversation keeps; none for a lookup agent.
    /// </summary>
    public ModelPair? Pair { get; init; }
}
