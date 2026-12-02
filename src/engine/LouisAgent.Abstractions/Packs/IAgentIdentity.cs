using LouisAgent.Abstractions.Packs.Sequences;
using Microsoft.Extensions.FileProviders;

namespace LouisAgent.Abstractions.Packs;

/// <summary>
/// Who an agent is (CL15, ADR 0027): its name, its modes, its own roles, the packs it uses and the agents it may ask,
/// by name. It has no tools of its own: everything it can do comes from packs. It may hold workflow code that uses its
/// own packs' public types (the voorman identity's triage workflow, Phase 6); a pack never references another pack or
/// an identity.
/// </summary>
public interface IAgentIdentity
{
    /// <summary>
    /// The name <c>IDENTITIES</c> loads it by ("acme"); its modes are <c>agents/{name}/…</c>. Lowercase letters, digits
    /// and dashes.
    /// </summary>
    string Name { get; }

    /// <summary>Its modes, its own subagents and its own lookup agent roles: content, never converted to MCP.</summary>
    IFileProvider Prompts { get; }

    /// <summary>
    /// The packs it uses, by name: whatever the catalogue holds as "shops" serves, our compiled pack today or an MCP
    /// server named "shops" (F36); the identity can't tell.
    /// </summary>
    IReadOnlyList<string> Packs { get; }

    /// <summary>
    /// The mode a session that names none runs, as <c>{name}/{mode}</c>. None: a session names its own.
    /// </summary>
    string? DefaultVoice => null;

    /// <summary>
    /// Whether it's a demonstration (F127.2): a made-up business a visitor tries on a showroom, so what it sends on, a
    /// booking or a lead, is marked a demo. No, unless it says so.
    /// </summary>
    bool IsDemonstration => false;

    /// <summary>
    /// The agents it may ask (F127.3.1), by their addresses: <c>acme</c> for an identity in its own voice,
    /// <c>acme.cook</c> for one of its roles. None, unless it says so: an identity calls only whom it names.
    /// </summary>
    IReadOnlyList<string> Calls => [];

    /// <summary>
    /// The fixed orders of agents it runs, each built from addresses in its own <see cref="Calls"/>. None, unless it
    /// says so: an agent that declares none decides whom to ask, as before.
    /// </summary>
    IReadOnlyList<AgentSequence> Sequences => [];

    /// <summary>
    /// Whether an asked agent's answer goes to the user as it is, ending the turn there (F127.3.1, from ADR 0079's
    /// setting), so this agent's model never writes it out again. Off unless it says so: an agent that asks to then
    /// speak for itself, as a guide does, keeps the last word.
    /// </summary>
    bool RelaysAnswersWhole => false;

    /// <summary>
    /// The tool every answer of this agent ends with, by its name (FX139): a guide that always offers the visitor
    /// choices names its <c>Offer</c>, and the engine asks for it when an answer ends without it. None unless it says
    /// so.
    /// </summary>
    string? EndsEachAnswerWith => null;

    /// <summary>
    /// What the person says to stop, such as the guide's "Stop here": after it, an answer owes no
    /// <see cref="EndsEachAnswerWith"/> tool, so the agent says goodbye and offers nothing. None unless it says so.
    /// </summary>
    IReadOnlyList<string> StopsOn => [];
}
