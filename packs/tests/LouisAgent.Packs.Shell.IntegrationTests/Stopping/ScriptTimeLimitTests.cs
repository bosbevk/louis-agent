using LouisAgent.Abstractions.Tools.Scripts;
using Microsoft.Extensions.AI;

namespace LouisAgent.Packs.Shell.IntegrationTests.Stopping;

/// <summary>A script past its time answers soon after it, whatever it left running, reading or holding.</summary>
[Category("Integration")]
public class ScriptTimeLimitTests
{
    /// <summary>The time each script is given, in seconds, far less than it would take.</summary>
    private const int Limit = 2;

    /// <summary>More than a pipe holds, so a script that never reads it leaves the writer waiting.</summary>
    private static readonly string Megabyte = new('x', 1 << 20);

    private string _root = null!;

    /// <summary>A workspace of the test's own.</summary>
    [SetUp]
    public void SetUp() => _root = Directory.CreateTempSubdirectory("script-limit-").FullName;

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
    /// The script is killed at its limit and the call answers then, with what it printed: when it only waits, when it
    /// ended but left a program holding its output, and when it never reads its input.
    /// </summary>
    [TestCase("echo printed; sleep 30", false, TestName = "AScriptPastItsLimit_IsKilledThen")]
    [TestCase("sleep 30 & echo printed", false, TestName = "AProgramLeftHoldingTheOutput_EndsAtTheLimit")]
    [TestCase("echo printed; sleep 30", true, TestName = "AScriptThatNeverReadsItsInput_IsKilledThen")]
    public async Task AScriptPastItsLimit_AnswersThen(string script, bool withInput)
    {
        Outside.Tool(BashRunner.FindBash(null) is not null, "bash is not installed");
        var tools = new BashTools(_root, new ScriptInterpreters());
        var arguments = new AIFunctionArguments
        {
            ["script"] = script,
            ["standardInput"] = withInput ? Megabyte : "",
            ["timeoutSeconds"] = Limit
        };

        using var call = new StartedCall(StartedCall.FunctionOf(tools, nameof(BashTools.BashRun)), arguments);
        string answer = await call.AnswerInTimeAsync();

        Assert.That(answer, Does.Contain("was killed").And.Contain("printed"));
    }
}
