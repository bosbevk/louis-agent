using LouisAgent.Abstractions.Tools;
using LouisAgent.Abstractions.Tools.Scripts;
using LouisAgent.Testing.Logging;
using LouisAgent.Testing.Stopping;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging;

namespace LouisAgent.Packs.Shell.IntegrationTests.Stopping;

/// <summary>A script past its time answers soon after it, whatever it left running, reading or holding.</summary>
[Category("Integration")]
public class ScriptTimeLimitTests
{
    /// <summary>The time each script is given, in seconds, far less than it would take.</summary>
    private const int Limit = 2;

    /// <summary>More than a pipe holds, so a script that never reads it leaves the writer waiting.</summary>
    private static readonly string Megabyte = new('x', 1 << 20);

    /// <summary>How many seconds a program left behind runs unstopped, longer than a test watches it.</summary>
    private const int Outlives = 20;

    private string _root = null!;
    private TickFile _ticks = null!;

    /// <summary>A workspace of the test's own.</summary>
    [SetUp]
    public void SetUp()
    {
        _root = Directory.CreateTempSubdirectory("script-limit-").FullName;
        _ticks = new TickFile(_root);
    }

    /// <summary>Clears the workspace, unless a program that wasn't stopped still holds it.</summary>
    [TearDown]
    public void TearDown()
    {
        try
        {
            Directory.Delete(_root, recursive: true);
        }
        catch (Exception held) when (held is IOException or UnauthorizedAccessException)
        {
        }
    }

    /// <summary>
    /// The script is killed at its limit and the call answers then, with what it printed: when it only waits, and when
    /// it never reads its input.
    /// </summary>
    [TestCase(false, TestName = "AScriptPastItsLimit_IsKilledThen")]
    [TestCase(true, TestName = "AScriptThatNeverReadsItsInput_IsKilledThen")]
    public async Task AScriptPastItsLimit_AnswersThen(bool withInput)
    {
        string answer = await AnswerOfAsync("echo printed; sleep 30", withInput ? Megabyte : "");

        Assert.That(answer, Does.Contain("was killed").And.Contain("printed"));
    }

    /// <summary>A program a script left behind, holding its output, is stopped at the script's limit.</summary>
    [Test]
    public async Task AProgramLeftHoldingTheOutput_EndsAtTheLimit()
    {
        string answer = await AnswerOfAsync($"({TickFile.BashLoop(Outlives)}) & echo printed");

        Assert.That(answer, Does.Contain("was killed").And.Contain("printed"));
        Assert.That(await _ticks.IsGrowingAsync(), Is.False, "the program still runs");
    }

    /// <summary>
    /// A program that went out of the agent's reach, by taking a session of its own, is said to be running still,
    /// never to be killed, and the log says so too.
    /// </summary>
    [Test]
    public async Task AProgramOutOfReach_IsSaidToBeRunningStill()
    {
        RequireSetsid();
        using var log = KeptLog.OfTheTools();

        string answer = await AnswerOfAsync(
            $"setsid bash -c '{TickFile.BashLoop(Outlives)}' & printf 'x%.0s' $(seq 5000); echo printed");

        Assert.That(log.LinesFrom(LogLevel.Warning),
            Has.One.Match("^bash, process [0-9]+,.* may still be running$").And.None.Contains("setsid"));
        Assert.That(answer, Does.Contain("It may still be running").And.Contain("printed")
            .And.Not.Contain("was killed"));
        // A tool that answers with the end of an output keeps about this much, so what was said first stays in it.
        Assert.That(answer, Has.Length.LessThan(3000));
        Assert.That(await _ticks.IsGrowingAsync(), Is.True, "the program was stopped, so it wasn't out of reach");
    }

    /// <summary>
    /// A run that left a program out of reach is marked so, for a caller that reads only part of its output.
    /// </summary>
    [Test]
    public void AProgramOutOfReach_IsMarkedOnTheResult()
    {
        RequireSetsid();

        var result = ProcessRunner.Run("bash", ["-c", $"setsid bash -c '{TickFile.BashLoop(Outlives)}' &"], _root,
            TimeSpan.FromSeconds(Limit), ChildAccount.Host);

        Assert.That((result.MayStillRun, result.TimedOut), Is.EqualTo((true, false)), result.Output);
    }

    /// <summary>
    /// Read apart, such a run says so as its error, and quotes the program's own error there.
    /// </summary>
    [Test]
    public async Task AProgramOutOfReach_ReadApart_IsSaidOnTheError()
    {
        RequireSetsid();
        string[] script = ["-c", $"setsid bash -c '{TickFile.BashLoop(Outlives)}' & echo printed; echo warned >&2"];
        var start = ProcessRunner.CreateStartInfo(BashRunner.FindBash(null)!, script, _root, ChildAccount.Host);

        var result = await ProcessRunner.RunApartAsync(start, TimeSpan.FromSeconds(Limit));

        Assert.That((result.MayStillRun, result.TimedOut, result.Output), Is.EqualTo((true, false, "")));
        Assert.That(result.Error,
            Does.Contain("It may still be running").And.EndWith("The end of what it printed: warned"));
    }

    /// <summary>Skips the test where no program can take a session of its own, as none can on Windows.</summary>
    private void RequireSetsid()
    {
        Assume.That(OperatingSystem.IsWindows(), Is.False, "a program on Windows can't leave the agent's job this way");
        var found = ProcessRunner.Run("setsid", ["true"], _root, TimeSpan.FromSeconds(10), ChildAccount.Host);
        Outside.Tool(found.ExitCode == 0, $"setsid is not installed: {found.Output}");
    }

    /// <summary>What the bash tool answers for a script given the limit, checked to come in time.</summary>
    private async Task<string> AnswerOfAsync(string script, string input = "")
    {
        Outside.Tool(BashRunner.FindBash(null) is not null, "bash is not installed");
        var tools = new BashTools(_root, new ScriptInterpreters());
        var arguments = new AIFunctionArguments
        {
            ["script"] = script,
            ["standardInput"] = input,
            ["timeoutSeconds"] = Limit
        };

        using var call = new StartedCall(StartedCall.FunctionOf(tools, nameof(BashTools.BashRun)), arguments);
        return await call.AnswerInTimeAsync();
    }
}
