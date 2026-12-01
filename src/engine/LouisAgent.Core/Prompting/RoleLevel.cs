namespace LouisAgent.Core.Prompting;

/// <summary>
/// The level a session runs at, which is its depth: the agent the user talks to, a subagent it delegates to, or a
/// lookup agent a subagent hands one task to. A prompt's header names its level (ADR 0133), and only level 0 has the
/// router.
/// </summary>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0133-subagents-live-inside-their-agent.md">ADR 0133: subagents live inside their agent</seealso>
public enum RoleLevel
{
    /// <summary>
    /// Level 0: the agent the user talks to (a product's chat, the CLI, Rider's chat); its voice is in
    /// <c>agents/</c>.
    /// </summary>
    Agent = 0,

    /// <summary>Level 1: a subagent a level-0 session delegates to, on the same loop with less context.</summary>
    Subagent = 1,

    /// <summary>
    /// Level 2: a lookup agent a subagent hands one task and one of its tools to (ADR 0021), on the small model
    /// <c>Agent:LookupLlms</c> names.
    /// </summary>
    Lookup = 2,
}
