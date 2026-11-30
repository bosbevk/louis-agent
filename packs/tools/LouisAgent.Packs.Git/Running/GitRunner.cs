using LouisAgent.Composition.Tools;
using LouisAgent.Composition.Messages;
using LouisAgent.Composition.Messages.Holes.Processes;
using LouisAgent.Packs.Git.Messages;

namespace LouisAgent.Packs.Git.Running;
/// <summary>
/// The one way git runs (ADR 0004): each argument separate (no command line to split), in the workspace or the folder
/// ACP set (<c>AGENT_WORKING_DIRECTORY</c>), 30 seconds at most, with no optional lock. A non-zero exit carries git's
/// own words. One per toolset, shared by its five tool classes. A read goes through <see cref="Read"/>, which runs
/// no program the repository's configuration names.
/// </summary>
/// <remarks>
/// A git command can run code the repository holds: its hooks, a filesystem monitor (<c>core.fsmonitor</c>), the
/// clean filter, diff driver and textconv its <c>.gitattributes</c> name, and the program that checks a signature.
/// The git pack's reads are declared read-only and closed-world (ADR 0028), so a read turns each of those off: no
/// optional lock (no <c>post-index-change</c>), the monitor off, no signature check, and the attributes read from
/// git's empty tree, so none of them names a filter or a driver. The diff-shaped reads add <c>--no-ext-diff</c> and
/// <c>--no-textconv</c> themselves. The cost: a read ignores the repository's <c>.gitattributes</c>, so a line-ending
/// rule there doesn't shape what a status or a diff shows.
/// </remarks>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0028-packs-stay-convertible-to-mcp.md">ADR 0028: packs stay convertible to MCP</seealso>
public sealed class GitRunner(string workspaceRoot)
{
    /// <summary>
    /// Git takes no optional lock, so a status never rewrites the index on its own, and the repository's
    /// <c>post-index-change</c> hook, code the workspace holds, never runs on a read.
    /// </summary>
    private static readonly Dictionary<string, string> NoOptionalLocks = new() { ["GIT_OPTIONAL_LOCKS"] = "0" };

    /// <summary>The empty tree's id in a SHA-1 repository, for when git can't be asked.</summary>
    private const string EmptyTreeSha1 = "4b825dc642cb6eb9a060e54bf8d69288fbee4904";

    /// <summary>The empty tree's id in this repository's hash, asked of git once.</summary>
    private readonly Lazy<string> _emptyTree = new(() => EmptyTreeOf(WorkingDirectoryOf(workspaceRoot)));

    /// <summary>Runs git with these arguments and gives back what it said, or why it failed.</summary>
    /// <param name="args">Git's arguments, each one its own.</param>
    /// <param name="whenEmpty">
    /// The git toolset's own text for when git printed nothing; null for <c>ToolMessage.SucceededNoOutput</c>.
    /// </param>
    public string Run(IReadOnlyList<string> args, GitToolMessage? whenEmpty = null)
    {
        var result = ProcessRunner.Run("git", args, WorkingDirectoryOf(workspaceRoot), TimeSpan.FromSeconds(30),
            environment: NoOptionalLocks);
        if (result.TimedOut) return MessageText.Format(GitToolMessage.GitTimeout);

        var failed = new ExitCodeHoles(result.ExitCode, result.Output.Trim());
        if (result.ExitCode != 0) return MessageText.Format(ToolMessage.ExitCode, failed).Trim();
        if (!string.IsNullOrWhiteSpace(result.Output)) return ProcessRunner.Truncate(result.Output.Trim());
        return whenEmpty is { } own ? MessageText.Format(own) : MessageText.Format(ToolMessage.SucceededNoOutput);
    }

    /// <summary>
    /// Runs a git read, with every program the repository could name turned off, so the read stays a read.
    /// </summary>
    /// <param name="args">The read's own arguments, after git's options.</param>
    /// <param name="whenEmpty">As for <see cref="Run"/>.</param>
    public string Read(IReadOnlyList<string> args, GitToolMessage? whenEmpty = null) =>
        Run(
        [
            "-c", "core.fsmonitor=false", "-c", "log.showSignature=false", $"--attr-source={_emptyTree.Value}",
            .. args,
        ], whenEmpty);

    /// <summary>Where git runs: the folder ACP set, or the workspace.</summary>
    private static string WorkingDirectoryOf(string workspaceRoot) =>
        Environment.GetEnvironmentVariable("AGENT_WORKING_DIRECTORY") ?? workspaceRoot;

    /// <summary>The empty tree's id as git hashes it here, SHA-1 or SHA-256; SHA-1's when git can't say.</summary>
    private static string EmptyTreeOf(string workingDirectory)
    {
        var hashed = ProcessRunner.Run("git", ["hash-object", "-t", "tree", "--stdin"], workingDirectory,
            TimeSpan.FromSeconds(10), standardInput: "", environment: NoOptionalLocks);
        string id = hashed.Output.Trim();
        return hashed.ExitCode == 0 && id.Length > 0 ? id : EmptyTreeSha1;
    }
}
