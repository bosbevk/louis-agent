using System.ComponentModel;
using System.Globalization;
using LouisAgent.Abstractions.Logging;
using LouisAgent.Abstractions.Messages;
using LouisAgent.Abstractions.Tools;
using LouisAgent.Core.Logging;
using LouisAgent.Core.Messages;
using LouisAgent.Orchestrator.Comms;
using LouisAgent.Orchestrator.Messages;
using LouisAgent.Orchestrator.Messages.Holes.Checks;
using LouisAgent.Orchestrator.Messages.Holes.Runs;
using Microsoft.Extensions.Logging;

namespace LouisAgent.Orchestrator.Tools.Checks;

/// <summary>
/// The orchestrator's checks of a fix the coding agent claims: the commit is really on its branch, the failing
/// request now answers, the service's tests pass. A claim is not proof; these run against the repository and the
/// service itself. Every public method is a tool.
/// </summary>
/// <remarks>
/// Split from <see cref="ServiceTools"/> by responsibility: that class calls the coder and records the decisions,
/// this one checks the work.
/// </remarks>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0034-code-a-person-can-maintain.md">ADR 0034: code a person can maintain</seealso>
internal sealed class FixChecks(
    OrchestratorOptions options,
    ChildAccount account,
    IReadOnlySet<string> methods,
    CommsLog comms)
{
    private static readonly ILogger Log = AgentLogging.For<FixChecks>();
    private static readonly TimeSpan DotNetTimeout = TimeSpan.FromMinutes(5);

    /// <summary>How much of a replay's output the model reads when it printed no status line.</summary>
    private const int ResponseTail = 2000;

    /// <summary>What a replayed request is started with: the service's error log pointed at the replay's own.</summary>
    public static Dictionary<string, string> ReplayEnvironment(OrchestratorOptions options) =>
        new() { ["ERROR_LOG_PATH"] = options.ReplayErrorsLogPath };

    /// <summary>How much of the test run's output the model reads, enough for its summary.</summary>
    private const int TestsTail = 2500;

    private readonly ServiceRepository _repository = new(options, account);

    /// <summary>Checks a commit louis-agent says it made, in the service's own repository.</summary>
    [Description(
        "Checks a commit louis-agent says it made, directly in the service's git repository: the commit exists, " +
        "it is on the reported branch, that branch is checked out and starts from the tip of main, the commit is NOT on " +
        "main (fixes go through review), it changed files, and the working tree is clean. Returns each check as " +
        "PASS/FAIL plus the commit's author, message and changed files, ending with VERIFIED or NOT VERIFIED.")]
    // Only git's reads, each run with every program the repository's configuration names turned off.
    [ToolEffect(ReadOnly = true, Idempotent = true, OpenWorld = false)]
    public string VerifyFixCommit(
        [Description("The commit hash louis-agent reported (7-40 hex characters).")]
        string commit,
        [Description("The branch louis-agent reported, e.g. fix/order-total-abc123.")]
        string branch)
    {
        if (!ServiceRepository.IsCommitHash(commit))
            return MessageText.Format(OrchestratorToolMessage.InvalidCommitHash);
        if (!ServiceRepository.IsBranchName(branch))
            return MessageText.Format(OrchestratorToolMessage.InvalidBranchName);

        var verifying = new VerifyingCommitHoles(commit, branch);
        Info(OrchestratorLogMessage.VerifyingCommit, verifying);
        var (report, ok) = _repository.Verify(commit, branch);
        foreach (string line in report.Split('\n', StringSplitOptions.RemoveEmptyEntries))
        {
            var result = new ResultHoles(line.TrimEnd());
            Info(OrchestratorLogMessage.Result, result);
        }

        comms.Check($"VerifyFixCommit({commit}, {branch})", ok ? "**VERIFIED**" : "**NOT VERIFIED**", report);
        return report;
    }

    /// <summary>Calls a service method again on the code that's checked out, to see whether it still fails.</summary>
    [Description(
        "Calls one of the service's API methods again with the same arguments, against the code currently checked " +
        "out (after a fix: the fix branch), to see whether the exception still happens. Replays never reach the " +
        "production error log. Returns the exit code and the service's response: a line starting with 200 is " +
        "success, 500 means it still fails.")]
    // Runs the service's own code, which can do more than this says.
    [ToolEffect(ReadOnly = false, Destructive = true, Idempotent = false, OpenWorld = true)]
    public string ReplayRequest(
        [Description("The API method, as in the error event (e.g. order-total).")]
        string method,
        [Description("The order id argument from the error event.")]
        int orderId,
        CancellationToken cancellationToken = default)
    {
        if (!methods.Contains(method))
        {
            var unknown = new UnknownMethodHoles(method, string.Join(", ", methods));
            return MessageText.Format(OrchestratorToolMessage.UnknownMethod, unknown);
        }

        // Replays log their errors to a file of their own, so they never reach the production error log.
        string order = orderId.ToString(CultureInfo.InvariantCulture);
        var replaying = new ReplayingHoles(method, order);
        Info(OrchestratorLogMessage.Replaying, replaying);
        Directory.CreateDirectory(options.ReplayErrorsDirectory);
        var replayEnvironment = ReplayEnvironment(options);
        var run = ProcessRunner.Run("dotnet", ["run", "--project", options.ServiceProject, "--", method, order],
            options.ServiceRoot, DotNetTimeout, account, environment: replayEnvironment,
            cancellationToken: cancellationToken);
        return ReportReplay(run, $"{method} {order}");
    }

    /// <summary>Writes how a replay came out to the log and the comms log, and answers the model with it.</summary>
    internal string ReportReplay(ProcessRunner.Result run, string request)
    {
        string check = $"{nameof(ReplayRequest)}({request})";
        if (run.MayStillRun) return ReportStillRunning(run, check);

        string response = LastLine(run.Output, "200 ", "500 ") ?? ProcessRunner.Tail(run.Output, ResponseTail);
        Report(check, response);
        return ExitCodeAnd(run, response);
    }

    /// <summary>Runs the service's whole test suite on the code that's checked out.</summary>
    [Description("Runs the service's whole test suite (dotnet test in the service repository) on the code currently " +
                 "checked out. Returns the exit code and the end of the output with the pass/fail summary.")]
    // Runs the service's own build and tests, which can do more than this says.
    [ToolEffect(ReadOnly = false, Destructive = true, Idempotent = false, OpenWorld = true)]
    public string RunServiceTests(CancellationToken cancellationToken = default)
    {
        Info(OrchestratorLogMessage.RunningTests);
        var run = ProcessRunner.Run("dotnet", ["test"], options.ServiceRoot, DotNetTimeout, account,
            cancellationToken: cancellationToken);
        return ReportTests(run);
    }

    /// <summary>Writes how a test run came out to the log and the comms log, and answers the model with it.</summary>
    internal string ReportTests(ProcessRunner.Result run)
    {
        const string check = nameof(RunServiceTests);
        if (run.MayStillRun) return ReportStillRunning(run, check);

        var exitCode = new ExitCodeHoles(run.ExitCode);
        string summary = LastLine(run.Output, "Passed!", "Failed!") ??
                         MessageText.Format(OrchestratorToolMessage.ExitCode, exitCode);
        Report(check, summary);
        return ExitCodeAnd(run, ProcessRunner.Tail(run.Output, TestsTail));
    }

    /// <summary>
    /// Reports a check whose program may still run by what the runner says of it. A line that program printed before it
    /// hung would read as how the check came out.
    /// </summary>
    private string ReportStillRunning(ProcessRunner.Result run, string check)
    {
        string said = ProcessRunner.Tail(run.Output);
        Report(check, said);
        return ExitCodeAnd(run, said);
    }

    /// <summary>Writes a check's result to the log and, on one line, to the comms log.</summary>
    private void Report(string check, string result)
    {
        var reported = new ResultHoles(result);
        Info(OrchestratorLogMessage.Result, reported);
        comms.Check(check, $"`{result.ReplaceLineEndings(" ")}`");
    }

    /// <summary>A process's result for the model: its exit code, whether it timed out, then its output.</summary>
    private static string ExitCodeAnd(ProcessRunner.Result run, string output)
    {
        string timedOut = run.TimedOut ? MessageText.Format(OrchestratorToolMessage.TimedOutSuffix) : "";
        var ended = new ExitCodeAndOutputHoles(run.ExitCode, timedOut, output);
        return MessageText.Format(OrchestratorToolMessage.ExitCodeAndOutput, ended);
    }

    /// <summary>Logs a step the orchestrator took, tagged so it reads apart from louis-agent's lines.</summary>
    private static void Info(OrchestratorLogMessage message, object? values = null) =>
        Log.Log(LogLevel.Information, message, values, tag: "orchestrator");

    /// <summary>The last line of a process's output that starts with one of the prefixes, such as "Passed!".</summary>
    private static string? LastLine(string output, params string[] prefixes) =>
        output.Split('\n').Select(l => l.Trim())
            .LastOrDefault(l => prefixes.Any(p => l.StartsWith(p, StringComparison.Ordinal)));
}
