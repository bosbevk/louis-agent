using LouisAgent.Abstractions.Messages;
using LouisAgent.Abstractions.Tools;
using LouisAgent.Accounts.Config.Folders;
using LouisAgent.Accounts.Messages;
using LouisAgent.Accounts.Messages.Holes.SignInKeys;

namespace LouisAgent.Accounts.Config;

/// <summary>
/// Stops the start unless the sign-in keys' folder is the app's alone: the user what the agent starts runs as doesn't
/// own it, can't read it, write in it or go into it, and can't put another in its place.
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

    /// <summary>
    /// The checks as <c>test</c> names them. An owner can always open a folder to itself, however closed it is now, so
    /// owning one counts as reaching it.
    /// </summary>
    private const string Owns = "-O", Reads = "-r", WritesIn = "-w", GoesInto = "-x";

    /// <summary>
    /// Asks each check of the folder itself as the runner, and stops on any answer but "can't", a failed or late check
    /// too; with no runner there is no other user to ask about.
    /// </summary>
    public static void Check(string folder, ChildAccount runner, Func<string, ProcessRunner.Result> runnersCheck)
    {
        if (runner.RunAs is not { } user) return;
        string[] checks = [Owns, Reads, WritesIn, GoesInto];
        if (checks.All(check => IsRefused(runnersCheck(check)))) return;

        var shared = new SignInKeysFolderSharedHoles(folder, user);
        throw new InvalidOperationException(MessageText.Format(AccountErrorMessage.SignInKeysFolderShared, shared));
    }

    /// <summary>
    /// Stops while the runner could put a folder of its own in the keys' folder's place, or in that of a folder or a
    /// link on the way there: it asks about each folder the path is looked up in.
    /// </summary>
    public static void CheckTheWay(string folder, ChildAccount runner,
        Func<string, string, ProcessRunner.Result> runnersCheck)
    {
        if (runner.RunAs is not { } user) return;
        if (FolderOnTheWay.To(folder).FirstOrDefault(CanTakeSomethingOut) is not { } open) return;

        var shared = new SignInKeysFolderAboveSharedHoles(folder, open.FullPath, user);
        throw new InvalidOperationException(MessageText.Format(AccountErrorMessage.SignInKeysFolderAboveShared, shared));

        bool CanTakeSomethingOut(FolderOnTheWay above) =>
            !IsRefused(runnersCheck(Owns, above.FullPath)) ||
            (!above.KeepsWhatIsAnothers() && !IsRefused(runnersCheck(WritesIn, above.FullPath)));
    }

    /// <summary>Whether the answer is a "can't" that came in time, the only one that counts as a no.</summary>
    private static bool IsRefused(ProcessRunner.Result answer) => answer is { ExitCode: Cannot, TimedOut: false };

    /// <summary>The runner's own <c>test</c> of the folder, its arguments as data.</summary>
    public static ProcessRunner.Result AskTheRunner(string check, string folder, ChildAccount runner,
        TimeSpan timeout) =>
        ProcessRunner.Run("test", [check, folder], Path.GetPathRoot(folder)!, timeout, runner);
}
