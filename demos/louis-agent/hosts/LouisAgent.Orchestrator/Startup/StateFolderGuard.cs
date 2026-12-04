using LouisAgent.Abstractions.Messages;
using LouisAgent.Abstractions.Tools;
using LouisAgent.Orchestrator.Messages;
using LouisAgent.Orchestrator.Messages.Holes.State;

namespace LouisAgent.Orchestrator.Startup;

/// <summary>
/// Stops the start when the runner could write the state folder, where the orchestrator writes its records as root:
/// the runner could swap a record for a link, and root would write through it.
/// </summary>
internal static class StateFolderGuard
{
    /// <summary>What <c>test -w</c> answers when the folder can't be written.</summary>
    private const int CantWrite = 1;

    /// <summary>How long the runner's check may take before it counts as no answer.</summary>
    public static readonly TimeSpan CheckTimeout = TimeSpan.FromSeconds(10);

    /// <summary>
    /// Asks the runner's check of the folder, and stops on any answer but "can't write", a failed or late check too;
    /// with no runner account there is no one else to ask.
    /// </summary>
    public static void Check(string folder, ChildAccount account, Func<string, ProcessRunner.Result> runnersCheck)
    {
        if (account.RunAs is not { } runner) return;

        var answer = runnersCheck(folder);
        if (answer is { ExitCode: CantWrite, TimedOut: false }) return;

        var writable = new StateFolderWritableHoles(folder, runner);
        throw new InvalidOperationException(MessageText.Format(OrchestratorErrorMessage.StateFolderWritable, writable));
    }

    /// <summary>The runner's own <c>test -w</c> of a folder, its arguments as data.</summary>
    public static ProcessRunner.Result AskTheRunner(string folder, ChildAccount account) =>
        ProcessRunner.Run("test", ["-w", folder], "/", CheckTimeout, account);
}
