using LouisAgent.Abstractions.Sessions;
using LouisAgent.Core.Agent.Approvals;
using LouisAgent.Core.Agent.Tools;
using LouisAgent.Packs.Git;
using LouisAgent.Packs.Triage.Tools;

namespace LouisAgent.Coding.Tests;

/// <summary>
/// The coding demo asks a person before a push leaves the machine, and runs everything else: a file written, a build,
/// and the triage team's hand-off to a person, which nobody is there to approve.
/// </summary>
public class AskBeforePushTests
{
    /// <summary>A destructive tool's effect, as the git, files and triage packs declare theirs.</summary>
    private static readonly ToolEffect Destructive = new(ReadOnly: false, Destructive: true, Idempotent: false,
        OpenWorld: true);

    /// <summary>A push is asked about first.</summary>
    [Test]
    public void APush_IsAskedAbout()
    {
        var decided = AskBeforePush.Instance.Decide(Destructive, nameof(GitRemoteTools.Push), identity: null);

        Assert.That(decided, Is.EqualTo(ToolApproval.Ask));
    }

    /// <summary>Any other tool runs, destructive or not, for any identity.</summary>
    [TestCase("WriteWorkspaceFile")]
    [TestCase("DotNetBuild")]
    [TestCase(nameof(RunTools.RaiseToPerson))]
    public void AnyOtherTool_Runs(string tool)
    {
        var triage = new TurnIdentity("triage", IsDemonstration: false);

        var decided = AskBeforePush.Instance.Decide(Destructive, tool, triage);

        Assert.That(decided, Is.EqualTo(ToolApproval.Run));
    }
}
