using LouisAgent.Abstractions.Messages;
using LouisAgent.Abstractions.Tools;
using LouisAgent.Accounts.Messages;
using LouisAgent.Accounts.Messages.Holes.SignInKeys;

namespace LouisAgent.Accounts.Config;

/// <summary>
/// Stops the start unless the sign-in keys' folder is the app's alone: the user what the agent starts runs as can't
/// read it, write in it or go into it.
/// </summary>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0141-one-process-owns-the-skills.md">ADR 0141: what an agent starts runs as a user of its own</seealso>
/// <seealso href="https://learn.microsoft.com/en-us/aspnet/core/security/data-protection/configuration/overview?view=aspnetcore-11.0">Microsoft: only the app's own user reads, writes and creates in the keys' folder</seealso>
internal static class SignInKeysGuard
{
    /// <summary>What <c>test</c> answers when the user it runs as can't.</summary>
    private const int Cannot = 1;

    /// <summary>Asks one check of the folder as the runner, and gives up after the time it is handed.</summary>
    public delegate ProcessRunner.Result RunnersCheck(string check, string folder, ChildAccount runner,
        TimeSpan timeout);

    /// <summary>The checks asked of the folder, as <c>test</c> names them: reading, writing, going into it.</summary>
    private static readonly string[] Checks = ["-r", "-w", "-x"];

    /// <summary>
    /// Asks each check as the runner, and stops on any answer but "can't", a failed or late check too; with no runner
    /// there is no other user to ask about.
    /// </summary>
    public static void Check(string folder, ChildAccount runner, Func<string, ProcessRunner.Result> runnersCheck)
    {
        if (runner.RunAs is not { } user) return;
        if (Checks.All(check => runnersCheck(check) is { ExitCode: Cannot, TimedOut: false })) return;

        var shared = new SignInKeysFolderSharedHoles(folder, user);
        throw new InvalidOperationException(MessageText.Format(AccountErrorMessage.SignInKeysFolderShared, shared));
    }

    /// <summary>The runner's own <c>test</c> of the folder, its arguments as data.</summary>
    public static ProcessRunner.Result AskTheRunner(string check, string folder, ChildAccount runner,
        TimeSpan timeout) =>
        ProcessRunner.Run("test", [check, folder], Path.GetPathRoot(folder)!, timeout, runner);
}
