using LouisAgent.Composition.Tools;
using LouisAgent.Composition.Messages;
using LouisAgent.Composition.Messages.Holes.Processes;
using LouisAgent.Packs.Git.Messages;

namespace LouisAgent.Packs.Git.Running;
/// <summary>
/// The one way git runs (ADR 0004): each argument separate (no command line to split), in the workspace or the folder
/// ACP set (<c>AGENT_WORKING_DIRECTORY</c>), 30 seconds at most, with no optional lock. A non-zero exit carries git's
/// own words. One per toolset, shared by its five tool classes.
/// </summary>
public sealed class GitRunner(string workspaceRoot)
{
    /// <summary>
    /// Git takes no optional lock, so a status never rewrites the index on its own, and the repository's
    /// <c>post-index-change</c> hook, code the workspace holds, never runs on a read.
    /// </summary>
    private static readonly Dictionary<string, string> NoOptionalLocks = new() { ["GIT_OPTIONAL_LOCKS"] = "0" };

    /// <summary>Runs git with these arguments and gives back what it said, or why it failed.</summary>
    /// <param name="args">Git's arguments, each one its own.</param>
    /// <param name="whenEmpty">
    /// The git toolset's own text for when git printed nothing; null for <c>ToolMessage.SucceededNoOutput</c>.
    /// </param>
    public string Run(IReadOnlyList<string> args, GitToolMessage? whenEmpty = null)
    {
        string workingDir = Environment.GetEnvironmentVariable("AGENT_WORKING_DIRECTORY") ?? workspaceRoot;
        var result = ProcessRunner.Run("git", args, workingDir, TimeSpan.FromSeconds(30), environment: NoOptionalLocks);
        if (result.TimedOut) return MessageText.Format(GitToolMessage.GitTimeout);

        var failed = new ExitCodeHoles(result.ExitCode, result.Output.Trim());
        if (result.ExitCode != 0) return MessageText.Format(ToolMessage.ExitCode, failed).Trim();
        if (!string.IsNullOrWhiteSpace(result.Output)) return ProcessRunner.Truncate(result.Output.Trim());
        return whenEmpty is { } own ? MessageText.Format(own) : MessageText.Format(ToolMessage.SucceededNoOutput);
    }
}
