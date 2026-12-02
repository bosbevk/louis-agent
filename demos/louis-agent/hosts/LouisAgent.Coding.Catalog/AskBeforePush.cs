using LouisAgent.Abstractions.Sessions;
using LouisAgent.Core.Agent.Approvals;
using LouisAgent.Core.Agent.Tools;
using LouisAgent.Packs.Git;

namespace LouisAgent.Coding;

/// <summary>
/// The coding demo's rule for its tools: a push, which sends the agent's commits to another machine, waits for a
/// person's yes; everything else runs, the files it writes and the builds it starts among them, and the triage team's
/// hand-offs, which run with nobody there to answer.
/// </summary>
/// <remarks>
/// Strategy (Gang of Four), one implementation of core's <see cref="IApprovalPolicy"/>, as each provider is of its
/// seam (ADR 0003). It decides by the tool's name, since the demo's catalogue is the one place that knows its packs;
/// core's default, asking before anything destructive, would stop the coding agent before every file it writes.
/// </remarks>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0003-provider-strategies.md">ADR 0003: provider strategies</seealso>
public sealed class AskBeforePush : IApprovalPolicy
{
    /// <summary>The one rule, shared by every host of the demo.</summary>
    public static AskBeforePush Instance { get; } = new();

    /// <summary>A push is asked about; any other tool runs.</summary>
    public ToolApproval Decide(ToolEffect effect, string tool, TurnIdentity? identity) =>
        tool == nameof(GitRemoteTools.Push) ? ToolApproval.Ask : ToolApproval.Run;
}
