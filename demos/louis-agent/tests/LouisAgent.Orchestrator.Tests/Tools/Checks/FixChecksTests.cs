using LouisAgent.Abstractions.Messages;
using LouisAgent.Abstractions.Messages.Holes.Processes;
using LouisAgent.Abstractions.Tools;
using LouisAgent.Orchestrator.Comms;
using LouisAgent.Orchestrator.Tools.Checks;

namespace LouisAgent.Orchestrator.Tests.Tools.Checks;

/// <summary>
/// What the orchestrator reports of a check it ran: the line that says how it came out, unless the program may still be
/// running, which is then said instead. A check whose run was already stopped runs nothing.
/// </summary>
public class FixChecksTests
{
    /// <summary>What a service that answered and then hung had printed, longer than any answer keeps.</summary>
    private static readonly string Printed = $"{new string('x', 5000)}\n200 order-total 1003: 35.00\nPassed!  - 12\n";

    private string _dir = null!;

    /// <summary>A folder of the test's own, for the comms log.</summary>
    [SetUp]
    public void SetUp() => _dir = Directory.CreateTempSubdirectory("fix-checks-").FullName;

    /// <summary>The folder goes with the test.</summary>
    [TearDown]
    public void TearDown() => Directory.Delete(_dir, recursive: true);

    /// <summary>A replay that ended is reported by the service's status line alone.</summary>
    [Test]
    public void AReplayThatEnded_IsReportedByItsStatusLine()
    {
        string answer =
            Checks().ReportReplay(new ProcessRunner.Result(0, Printed, TimedOut: false), "order-total 1003");

        Assert.That(answer, Is.EqualTo("exit code 0\n200 order-total 1003: 35.00"));
        Assert.That(CommsLogText(), Does.Contain("`200 order-total 1003: 35.00`"));
    }

    /// <summary>A replay that may still run says so, though the service had answered 200 before it hung.</summary>
    [Test]
    public void AReplayThatMayStillRun_SaysSo_NotItsStatusLine()
    {
        string answer = Checks().ReportReplay(StillRunning(), "order-total 1003");

        Assert.That(answer, Does.Contain("It may still be running").And.Contain("200 order-total"));
        Assert.That(CommsLogText(), Does.Contain("It may still be running"));
    }

    /// <summary>A test run that may still run says so, though its tests had passed before it hung.</summary>
    [Test]
    public void ATestRunThatMayStillRun_SaysSo_NotItsSummary()
    {
        string answer = Checks().ReportTests(StillRunning());

        Assert.That(answer, Does.Contain("It may still be running").And.Contain("Passed!"));
        Assert.That(CommsLogText(), Does.Contain("It may still be running"));
    }

    /// <summary>A test run whose own run was already stopped starts nothing and ends as stopped.</summary>
    [Test]
    public void ATestRunAlreadyStopped_EndsAsStopped() =>
        Assert.That(() => Checks().RunServiceTests(new CancellationToken(canceled: true)),
            Throws.InstanceOf<OperationCanceledException>());

    /// <summary>The result the runner gives for a program it couldn't stop, its words first and then its output.</summary>
    private static ProcessRunner.Result StillRunning()
    {
        var notStopped = new ProgramNotStoppedHoles("dotnet", ProcessRunner.Tail(Printed, maxChars: 2000));
        return new ProcessRunner.Result(-1, MessageText.Format(ToolMessage.ProgramNotStopped, notStopped),
            TimedOut: false)
        { MayStillRun = true };
    }

    /// <summary>What the comms log holds.</summary>
    private string CommsLogText() => File.ReadAllText(Path.Combine(_dir, "agent-comms.md"));

    /// <summary>The checks, over this test's folder.</summary>
    private FixChecks Checks()
    {
        var options = new OrchestratorOptions
        {
            ServiceRoot = _dir,
            StateDirectory = _dir,
            ReplayErrorsDirectory = Path.Combine(_dir, "replay"),
            SkillsDirectory = _dir
        };
        var comms = new CommsLog(Path.Combine(_dir, "agent-comms.md"));
        return new FixChecks(options, ChildAccount.Host, new HashSet<string> { "order-total" }, comms);
    }
}
