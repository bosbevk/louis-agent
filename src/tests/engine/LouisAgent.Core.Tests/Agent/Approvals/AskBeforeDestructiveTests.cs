using LouisAgent.Abstractions.Sessions;
using LouisAgent.Core.Agent.Approvals;
using LouisAgent.Core.Agent.Tools;

namespace LouisAgent.Core.Tests.Agent.Approvals;

/// <summary>
/// The policy a host gets when it names none: a read and anything that destroys nothing runs, and anything that can
/// destroy, a tool that declared nothing among them, is asked about first.
/// </summary>
public class AskBeforeDestructiveTests
{
    /// <summary>The default, as every host without its own policy gets it.</summary>
    private static readonly IApprovalPolicy Policy = AskBeforeDestructive.Instance;

    /// <summary>A read runs, whoever the chat is for.</summary>
    [Test]
    public void ARead_Runs() =>
        Assert.That(Policy.Decide(new ToolEffect(ReadOnly: true, Destructive: false, Idempotent: true, OpenWorld: true),
            "WebSearch", identity: null), Is.EqualTo(ToolApproval.Run));

    /// <summary>A tool that adds and destroys nothing runs, even one that reaches past the machine.</summary>
    [Test]
    public void AToolThatDestroysNothing_Runs() =>
        Assert.That(
            Policy.Decide(new ToolEffect(ReadOnly: false, Destructive: false, Idempotent: false, OpenWorld: true),
                "SendLead", identity: null), Is.EqualTo(ToolApproval.Run));

    /// <summary>A tool that can destroy is asked about.</summary>
    [Test]
    public void ADestructiveTool_IsAskedAbout() =>
        Assert.That(
            Policy.Decide(new ToolEffect(ReadOnly: false, Destructive: true, Idempotent: false, OpenWorld: true),
                "Push", new TurnIdentity("coding", IsDemonstration: false)), Is.EqualTo(ToolApproval.Ask));

    /// <summary>A tool that declared nothing counts as destructive, so it is asked about too.</summary>
    [Test]
    public void AnUndeclaredTool_IsAskedAbout() =>
        Assert.That(Policy.Decide(ToolEffect.Undeclared, "SomeoneElsesTool", identity: null),
            Is.EqualTo(ToolApproval.Ask));
}
