using LouisAgent.Abstractions.Tools;
using LouisAgent.Abstractions.Tools.Scripts;
using LouisAgent.Core.Audit.Records;
using LouisAgent.Testing.Audit;
using LouisAgent.Testing.Logging;
using LouisAgent.Testing.Stopping;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging;

namespace LouisAgent.Packs.Shell.IntegrationTests.Stopping;

/// <summary>
/// A script whose program the machine won't let the agent kill is never reported as killed. The program runs as root
/// through <c>sudo</c>, which the user running the tests may start but not stop.
/// </summary>
[Category("Integration")]
public class RefusedKillTests
{
    /// <summary>How many seconds the program runs on before it ends by itself, longer than a test watches it.</summary>
    private const int Outlives = 20;

    /// <summary>A script that starts the program as root, which ticks in the workspace.</summary>
    private static readonly string StartsItAsRoot = $"sudo -n bash -c '{TickFile.BashLoop(Outlives)}'";

    private string _root = null!;
    private TickFile _ticks = null!;

    /// <summary>A workspace of the test's own, where this user may start a program it can't stop.</summary>
    [SetUp]
    public void SetUp()
    {
        Assume.That(OperatingSystem.IsWindows(), Is.False, "Windows has no sudo that runs a program as another user");
        Assume.That(Environment.IsPrivilegedProcess, Is.False, "root may stop any program");
        var asked = ProcessRunner.Run("sudo", ["-n", "true"], Path.GetTempPath(), TimeSpan.FromSeconds(10),
            ChildAccount.Host);
        Outside.Tool(asked.ExitCode == 0, $"this user can't use sudo without a password: {asked.Output}");

        _root = Directory.CreateTempSubdirectory("refused-kill-").FullName;
        _ticks = new TickFile(_root);
    }

    /// <summary>Clears the workspace, unless the program, which still runs, writes in it just then.</summary>
    [TearDown]
    public void TearDown()
    {
        if (_root is null) return;
        try
        {
            Directory.Delete(_root, recursive: true);
        }
        catch (Exception held) when (held is IOException or UnauthorizedAccessException)
        {
        }
    }

    /// <summary>
    /// Past its time, the answer is that it may still be running, never that the script was killed, and the audit says
    /// its outcome is unknown.
    /// </summary>
    [Test]
    public async Task AScriptPastItsLimit_ThatCantBeKilled_SaysSo()
    {
        var sink = new InMemoryAuditSink();
        var script = new AIFunctionArguments
        {
            ["script"] = StartsItAsRoot,
            ["timeoutSeconds"] = 3
        };

        using var call = new StartedCall(StartedCall.Audited(Bash(), sink), script);
        string answer = await call.AnswerInTimeAsync();

        Assert.That(answer, Does.Contain("It may still be running").And.Not.Contain("was killed"));
        Assert.That(sink.Records.Select(record => record.Outcome),
            Is.EqualTo(new AuditOutcome?[] { null, AuditOutcome.Unknown }));
        Assert.That(await _ticks.IsGrowingAsync(), Is.True, "the program was stopped, so nothing was refused");
    }

    /// <summary>
    /// Stopped by its caller, the call still ends as stopped, and the log says the program may still be running, since
    /// the call has no answer to say it in. The line names the program and never the script it ran.
    /// </summary>
    [Test]
    public async Task AStoppedCall_WhoseScriptCantBeKilled_StillEndsAsStopped_AndIsLogged()
    {
        using var log = KeptLog.OfTheTools();
        var script = new AIFunctionArguments { ["script"] = StartsItAsRoot };

        using var call = new StartedCall(Bash(), script);
        await _ticks.WaitForFirstTickAsync();

        await call.AssertStopsAsync();
        Assert.That(log.LinesFrom(LogLevel.Warning),
            Has.One.Contains("may still be running").And.None.Contains("sudo"));
        Assert.That(await _ticks.IsGrowingAsync(), Is.True, "the program was stopped, so nothing was refused");
    }

    /// <summary>The bash tool over the workspace.</summary>
    private AIFunction Bash() =>
        StartedCall.FunctionOf(new BashTools(_root, new ScriptInterpreters()), nameof(BashTools.BashRun));
}
