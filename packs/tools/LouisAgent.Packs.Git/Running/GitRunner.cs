using LouisAgent.Abstractions.Messages;
using LouisAgent.Abstractions.Messages.Holes.Processes;
using LouisAgent.Abstractions.Tools;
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
/// A git command can run code the repository holds: its hooks, a filesystem monitor (<c>core.fsmonitor</c>), the
/// program that checks a signature, and the programs a filter or diff driver names. The git pack's reads are declared
/// read-only and closed-world (ADR 0028), so a read turns each of those off. No optional lock, so a status never
/// rewrites the index and <c>post-index-change</c> never runs; the monitor and the signature check off; and every
/// driver program blanked. An attribute only names a driver, from whichever source (<c>.git/info/attributes</c>, a
/// <c>.gitattributes</c>, the file <c>core.attributesFile</c> names, the system's), and the program always comes from
/// configuration, under exactly these keys: <c>filter.*.clean</c>, <c>filter.*.smudge</c>, <c>filter.*.process</c>,
/// <c>diff.*.textconv</c> and <c>diff.*.command</c> (<see cref="DriverProgramKeys"/>). A read lists every one set and
/// passes it empty, so a driver any source names has nothing to run, while the repository's other attributes, its
/// line endings among them, still apply. A merge driver runs only on a write, so it stays out. When the keys can't be
/// listed the read doesn't run. The diff-shaped reads add <c>--no-ext-diff</c> and <c>--no-textconv</c> themselves.
/// A new read goes through <see cref="Read"/>, never <see cref="Run"/>.
/// </remarks>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0028-packs-stay-convertible-to-mcp.md">ADR 0028: packs stay convertible to MCP</seealso>
public sealed class GitRunner(string workspaceRoot, ChildAccount account)
{
    /// <summary>
    /// Git takes no optional lock, so a status never rewrites the index on its own, and the repository's
    /// <c>post-index-change</c> hook, code the workspace holds, never runs on a read.
    /// </summary>
    private static readonly Dictionary<string, string> NoOptionalLocks = new() { ["GIT_OPTIONAL_LOCKS"] = "0" };

    /// <summary>
    /// Every configuration key that names a program a filter or diff driver runs: a filter's clean, smudge and
    /// process, and a diff driver's textconv and command, as git's extended regular expression. <c>filter.a.clean</c>
    /// and <c>diff.my.driver.textconv</c> match; <c>merge.a.driver</c> and <c>filter.a.required</c> don't.
    /// </summary>
    public const string DriverProgramKeys = @"^(filter\..+\.(clean|smudge|process)|diff\..+\.(textconv|command))$";

    /// <summary>Git's exit code from <c>config --get-regexp</c> when no key matches.</summary>
    private const int NoKeyMatches = 1;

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
        var listed = Git(["config", "--name-only", "--get-regexp", DriverProgramKeys], ConfigTimeout);
        var unreadable = new GitConfigUnreadableHoles(listed.Output.Trim());
        if (listed.TimedOut || !ListedOrNone(listed))
            return MessageText.Format(GitToolMessage.GitConfigUnreadable, unreadable);

        // Each driver program the configuration names, passed empty as its own argument, then the read's own.
        var blanked = listed.Output.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .SelectMany(key => new[] { "-c", $"{key}=" });
        return Run(["-c", "core.fsmonitor=false", "-c", "log.showSignature=false", .. blanked, .. args], whenEmpty);
    }

    /// <summary>Git listed the keys, or said plainly that none is set; anything else is an error.</summary>
    private static bool ListedOrNone(ProcessRunner.Result listed) =>
        listed.ExitCode == 0 || (listed.ExitCode == NoKeyMatches && string.IsNullOrWhiteSpace(listed.Output));

    /// <summary>Git with these arguments, where the tools run, with no optional lock.</summary>
    private ProcessRunner.Result Git(IReadOnlyList<string> args, TimeSpan timeout) =>
        ProcessRunner.Run("git", args, Environment.GetEnvironmentVariable("AGENT_WORKING_DIRECTORY") ?? workspaceRoot,
            timeout, account, environment: NoOptionalLocks);
}
