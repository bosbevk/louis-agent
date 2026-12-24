using LouisAgent.Abstractions.Sessions;
using LouisAgent.Core.Agent.Approvals.Questions;
using LouisAgent.Core.Agent.Tools;
using LouisAgent.Core.Audit.Records.Decisions;
using Microsoft.Extensions.AI;

namespace LouisAgent.Core.Agent.Approvals;

/// <summary>
/// A turn's tools, each as the host's policy wants it for this chat: left as it is to run, marked for approval, every
/// time or not, so the tool loop stops before it runs, or answering every call with a refusal. A visitor may approve
/// nothing, so in a visitor's turn a tool the policy would ask about is refused instead, and no host can loosen that.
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
    private static AITool Gated(AITool tool, IApprovalPolicy policy, TurnIdentity? identity)
    {
        if (tool is not AIFunction function) return tool;
        var decided = policy.Decide(ToolEffect.Of(function), function.Name, identity);
        bool visitor = identity?.IsVisitor ?? false;
        return (decided, visitor) switch
        {
            // Nobody in a visitor's turn may answer the question, so it is never put.
            (ToolApproval.Ask or ToolApproval.AskEachTime, true) =>
                new RefusedTool(function, DecisionKind.RefusedToVisitor),
            (ToolApproval.Ask, false) => new ApprovalRequiredAIFunction(function),
            (ToolApproval.AskEachTime, false) => new EachTimeTool(new ApprovalRequiredAIFunction(function)),
            (ToolApproval.Run, _) => function,
            // A decision the gate doesn't know refuses: authorization fails closed, never into a run.
            _ => new RefusedTool(function, DecisionKind.Refused),
        };
    }
}
