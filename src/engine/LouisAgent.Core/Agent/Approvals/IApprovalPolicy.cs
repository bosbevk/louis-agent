using LouisAgent.Abstractions.Sessions;
using LouisAgent.Core.Agent.Tools;

namespace LouisAgent.Core.Agent.Approvals;

/// <summary>
/// A host's rule for which tools run, which are asked about first, which are asked about every time and which are
/// refused, from what each tool does to the world and who the chat runs as.
/// </summary>
/// <remarks>
/// Strategy: the engine asks the one policy the host named, the way it asks the provider strategies (ADR 0003), so a
/// host's rules are a named class it can test, and a host that names none gets <see cref="AskBeforeDestructive"/>.
/// </remarks>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0003-provider-strategies.md">ADR 0003: provider strategies</seealso>
public interface IApprovalPolicy
{
    /// <summary>
    /// Whether this tool runs, is asked about first, is asked about every time, or is refused, in a chat that runs as
    /// this identity.
    /// </summary>
    /// <param name="effect">What the tool declares it does to the world, read from its function.</param>
    /// <param name="tool">The tool's name.</param>
    /// <param name="identity">Who the chat runs as; none outside an identity's session.</param>
    ToolApproval Decide(ToolEffect effect, string tool, TurnIdentity? identity);
}
