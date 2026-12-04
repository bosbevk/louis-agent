using LouisAgent.Abstractions.Messages;
using LouisAgent.Abstractions.Messages.Holes.Processes;
using LouisAgent.Abstractions.Tools;
using LouisAgent.Abstractions.Tools.Git;
using LouisAgent.Packs.Git.Messages;
using LouisAgent.Packs.Git.Messages.Holes;

namespace LouisAgent.Packs.Git.Running;
/// <summary>
/// The one way git runs (ADR 0004): each argument separate (no command line to split), in the workspace or the folder
/// ACP set (<c>AGENT_WORKING_DIRECTORY</c>), 30 seconds at most, with no optional lock. A non-zero exit carries git's
/// own words. One per toolset, shared by its five tool classes. A read goes through <see cref="Read"/>, which runs
/// no program the repository's configuration names.
/// </summary>
/// <remarks>
/// A git command can run code the repository holds. The git pack's reads are declared read-only and closed-world
/// (ADR 0028), so a read runs with what <see cref="GitReads"/> gives: no file monitor, no signature check, every
/// driver program blanked and no optional lock; when the driver programs can't be listed the read doesn't run. The
/// diff-shaped reads add <see cref="GitReads.NoDiffPrograms"/> themselves. A new read goes through
/// <see cref="Read"/>, never <see cref="Run"/>.
/// </remarks>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0028-packs-stay-convertible-to-mcp.md">ADR 0028: packs stay convertible to MCP</seealso>
public sealed class GitRunner(string workspaceRoot, ChildAccount account)
{
    /// <summary>How long listing the configuration may take.</summary>
    private static readonly TimeSpan ConfigTimeout = TimeSpan.FromSeconds(10);

    /// <summary>How long one git command may take: 30 seconds.</summary>
    internal static readonly TimeSpan RunTimeout = TimeSpan.FromSeconds(30);

    /// <summary>Runs git with these arguments and gives back what it said, or why it failed.</summary>
    /// <param name="args">Git's arguments, each one its own.</param>
    /// <param name="whenEmpty">
    /// The git toolset's own text for when git printed nothing; null for <c>ToolMessage.SucceededNoOutput</c>.
    /// </param>
    public string Run(IReadOnlyList<string> args, GitToolMessage? whenEmpty = null)
    {
        var result = Git(args, RunTimeout);
        var tooSlow = new GitTimeoutHoles((int)RunTimeout.TotalSeconds);
        if (result.TimedOut) return MessageText.Format(GitToolMessage.GitTimeout, tooSlow);

        var failed = new ExitCodeHoles(result.ExitCode, result.Output.Trim());
        if (result.ExitCode != 0) return MessageText.Format(ToolMessage.ExitCode, failed).Trim();
        if (!string.IsNullOrWhiteSpace(result.Output)) return ProcessRunner.Truncate(result.Output.Trim());
        return whenEmpty is { } own ? MessageText.Format(own) : MessageText.Format(ToolMessage.SucceededNoOutput);
    }

    /// <summary>
    /// Runs a git read with every program the repository could name turned off, so the read stays a read; when git's
    /// configuration can't be listed, the read doesn't run.
    /// </summary>
    /// <param name="args">The read's own arguments, after git's options.</param>
    /// <param name="whenEmpty">As for <see cref="Run"/>.</param>
    public string Read(IReadOnlyList<string> args, GitToolMessage? whenEmpty = null)
    {
        var listed = Git(GitReads.ListDriverPrograms, ConfigTimeout);
        var unreadable = new GitConfigUnreadableHoles(listed.Output.Trim());
        if (listed.TimedOut || !GitReads.ListedOrNone(listed.ExitCode, listed.Output))
            return MessageText.Format(GitToolMessage.GitConfigUnreadable, unreadable);

        // Each driver program the configuration names, passed empty as its own argument, then the read's own.
        return Run([.. GitReads.Switches, .. GitReads.Blanked(listed.Output), .. args], whenEmpty);
    }

    /// <summary>Git with these arguments, where the tools run, with no optional lock.</summary>
    private ProcessRunner.Result Git(IReadOnlyList<string> args, TimeSpan timeout) =>
        ProcessRunner.Run("git", args, Environment.GetEnvironmentVariable("AGENT_WORKING_DIRECTORY") ?? workspaceRoot,
            timeout, account, environment: GitReads.NoOptionalLocks);
}
