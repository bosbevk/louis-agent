using LouisAgent.Abstractions.Tools;
using LouisAgent.Orchestrator.Startup;

namespace LouisAgent.Orchestrator.Tests.Startup;

/// <summary>
/// The orchestrator writes its records in the state folder as root, so it starts only when its runner can't write
/// there: any other answer from the runner's check, or none, stops the start, naming the folder.
/// </summary>
public class StateFolderGuardTests
{
    private const string Folder = "/state";

    /// <summary>A runner account, as the stack's containers set it.</summary>
    private static readonly ChildAccount Runner = new("skill-runner");

    /// <summary>The runner's check answering can't write: test -w's exit code 1, in time.</summary>
    [Test]
    public void AFolderTheRunnerCantWrite_LetsTheStartGoOn()
    {
        var cantWrite = new ProcessRunner.Result(1, "", TimedOut: false);

        Assert.That(() => StateFolderGuard.Check(Folder, Runner, _ => cantWrite), Throws.Nothing);
    }

    /// <summary>It can write (0), the check couldn't run (127), it ran out of time: each stops the start.</summary>
    [TestCase(0, false)]
    [TestCase(127, false)]
    [TestCase(1, true)]
    public void AnyOtherAnswer_StopsTheStart_NamingTheFolder(int exitCode, bool timedOut)
    {
        var answer = new ProcessRunner.Result(exitCode, "", timedOut);

        Assert.That(() => StateFolderGuard.Check(Folder, Runner, _ => answer),
            Throws.InvalidOperationException.With.Message.Contains(Folder));
    }

    /// <summary>The check is asked of the state folder itself.</summary>
    [Test]
    public void TheCheck_IsOfTheStateFolder()
    {
        string? asked = null;

        StateFolderGuard.Check(Folder, Runner, folder =>
        {
            asked = folder;
            return new ProcessRunner.Result(1, "", TimedOut: false);
        });

        Assert.That(asked, Is.EqualTo(Folder));
    }

    /// <summary>With no runner account, everything runs as the orchestrator's own user, so there is nothing to ask.</summary>
    [Test]
    public void WithNoRunner_NothingIsAsked()
    {
        bool asked = false;

        StateFolderGuard.Check(Folder, new ChildAccount(null), _ =>
        {
            asked = true;
            return new ProcessRunner.Result(0, "", TimedOut: false);
        });

        Assert.That(asked, Is.False);
    }
}
