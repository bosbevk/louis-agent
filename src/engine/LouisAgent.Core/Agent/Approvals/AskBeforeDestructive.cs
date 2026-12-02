using LouisAgent.Abstractions.Sessions;
using LouisAgent.Core.Agent.Tools;

namespace LouisAgent.Core.Agent.Approvals;

/// <summary>
/// The policy a host gets when it names none: a read and anything that destroys nothing runs, and anything that can
/// destroy is asked about first. A tool that declared nothing counts as destructive, so it is asked about too.
/// </summary>
public sealed class AskBeforeDestructive : IApprovalPolicy
{
    /// <summary>The one default, shared by every host that names no policy of its own.</summary>
    public static AskBeforeDestructive Instance { get; } = new();

    /// <summary>Asks about a destructive tool and runs the rest.</summary>
    public ToolApproval Decide(ToolEffect effect, string tool, TurnIdentity? identity) =>
        effect.Destructive ? ToolApproval.Ask : ToolApproval.Run;
}
