using LouisAgent.Abstractions.Tools;
using LouisAgent.Abstractions.Tools.Outcomes;
using LouisAgent.Orchestrator.Tools;
using LouisAgent.Testing;

namespace LouisAgent.Orchestrator.IntegrationTests;

/// <summary>
/// Looking at the service's repository before a fix changes nothing, so a look cut off at git's limit says nothing of
/// the fix's call. Changing the repository is the call's own work, so a change cut off does.
/// </summary>
[Category("Integration")]
public class SlowRepositoryTests
{
    /// <summary>How long git may take, far less than one that waits on the index would.</summary>
    private static readonly TimeSpan GitLimit = TimeSpan.FromSeconds(2);

    private string _dir = null!;

    /// <summary>A repository on main with one commit, whose index never answers whoever reads it.</summary>
    [SetUp]
    public void SetUp()
    {
        Assume.That(OperatingSystem.IsWindows(), Is.False, "Windows has no named pipe that can stand for a file");
        _dir = Directory.CreateTempSubdirectory("slow-repository-").FullName;
        Outside.Tool(Run("git", "--version").ExitCode == 0, "git is not installed");

        RunWell("git", "init", "-b", "main");
        RunWell("git", "-c", "user.name=test", "-c", "user.email=test@localhost", "commit", "--allow-empty", "-m", "x");
        RunWell("git", "branch", "fix/half-done");
    }

    /// <summary>The repository goes with the test.</summary>
    [TearDown]
    public void TearDown()
    {
        if (Directory.Exists(_dir)) Directory.Delete(_dir, recursive: true);
    }

    /// <summary>A repository already on main needs no change, so a status cut off says nothing of the call.</summary>
    [Test]
    public void AStatusCutOff_IsNotTheCallsOutcome()
    {
        BlockTheIndex();

        using var call = EffectOutcome.Watch();
        Repository().ReturnToMain();

        Assert.That(call.IsUnknown, Is.False);
    }

    /// <summary>Going back to main from a fix's branch is a change, so one cut off leaves the call unknown.</summary>
    [Test]
    public void ASwitchCutOff_IsUnknown()
    {
        RunWell("git", "switch", "fix/half-done");
        BlockTheIndex();

        using var call = EffectOutcome.Watch();
        string? problem = Repository().ReturnToMain();

        Assert.That(problem, Is.Not.Null, "git went back to main, so nothing was cut off");
        Assert.That(call.IsUnknown, Is.True);
    }

    /// <summary>The service's repository as the orchestrator checks it, its git given little time.</summary>
    private ServiceRepository Repository()
    {
        var options = new OrchestratorOptions
        {
            ServiceRoot = _dir,
            StateDirectory = Path.Combine(_dir, "state"),
            ReplayErrorsDirectory = Path.Combine(_dir, "replay"),
            SkillsDirectory = _dir
        };
        return new ServiceRepository(options, ChildAccount.Host) { GitLimit = GitLimit };
    }

    /// <summary>Puts a pipe nobody writes to in the index's place, which whoever opens it waits on.</summary>
    private void BlockTheIndex()
    {
        string index = Path.Combine(_dir, ".git", "index");
        File.Delete(index);
        RunWell("mkfifo", index);
    }

    /// <summary>Runs a program that the test can't go on without.</summary>
    private void RunWell(string program, params string[] args)
    {
        var run = Run(program, args);
        Assert.That(run.ExitCode, Is.Zero, $"{program} {string.Join(' ', args)}: {run.Output}");
    }

    /// <summary>Runs a program in the repository.</summary>
    private ProcessRunner.Result Run(string program, params string[] args) =>
        ProcessRunner.Run(program, args, _dir, TimeSpan.FromSeconds(30), ChildAccount.Host);
}
