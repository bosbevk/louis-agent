using LouisAgent.Abstractions.Sessions;
using LouisAgent.Core.Agent.Approvals;
using LouisAgent.Core.Agent.Tools;

namespace LouisAgent.Core.Mcp.Tests.Tools;

/// <summary>A host's policy that runs whatever is called, for a test about the call itself.</summary>
internal sealed class RunsAll : IApprovalPolicy
{
    /// <summary>Runs it.</summary>
    public ToolApproval Decide(ToolEffect effect, string tool, TurnIdentity? identity) => ToolApproval.Run;
}
