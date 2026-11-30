using LouisAgent.Composition.Sessions;
using LouisAgent.Core.Agent.Tools;
using Microsoft.Extensions.AI;

namespace LouisAgent.Core.Agent.Approvals;

/// <summary>
/// A turn's tools, each as the host's policy wants it for this chat: left as it is to run, marked for approval so the
/// tool loop stops before it runs, or answering every call with a refusal.
/// </summary>
internal static class ToolGate
{
    /// <summary>Each tool as the policy decides it for this identity, in the same order.</summary>
    /// <param name="tools">The chat's tools, as it was first sent them.</param>
    /// <param name="policy">The host's rule.</param>
    /// <param name="identity">Who the chat runs as; none outside an identity's session.</param>
    public static IReadOnlyList<AITool> Gate(IEnumerable<AITool> tools, IApprovalPolicy policy,
        TurnIdentity? identity) => [.. tools.Select(tool => Gated(tool, policy, identity))];

    /// <summary>
    /// One tool as the policy decides it; a tool the engine doesn't run itself, only declares, is left as it is.
    /// </summary>
    /// <remarks>A switch on the decision (ADR 0051), one arm a way the tool can go.</remarks>
    private static AITool Gated(AITool tool, IApprovalPolicy policy, TurnIdentity? identity)
    {
        if (tool is not AIFunction function) return tool;
        return policy.Decide(ToolEffect.Of(function), function.Name, identity) switch
        {
            ToolApproval.Ask => new ApprovalRequiredAIFunction(function),
            ToolApproval.Refuse => new RefusedTool(function),
            _ => function,
        };
    }
}
