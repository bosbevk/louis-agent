namespace LouisAgent.Abstractions.Tools.Git;

/// <summary>
/// What turns a git read into only a read: the switches that stop the file monitor and the signature check, every
/// driver program the configuration names passed empty, and no optional lock. Whoever runs a git read asks it.
/// </summary>
/// <remarks>
/// A git command can run code the repository holds: its hooks, a file monitor (<c>core.fsmonitor</c>), the program
/// that checks a signature, and the programs a filter or diff driver names. An attribute only names a driver, and
/// the program always comes from configuration under exactly <see cref="DriverProgramKeys"/>, so a read lists every
/// one set and passes it empty, while the repository's other attributes, its line endings among them, still apply.
/// No optional lock, so a status never rewrites the index and <c>post-index-change</c> never runs. A merge driver
/// runs only on a write, so it stays out. The diff-shaped reads add <see cref="NoDiffPrograms"/> themselves.
/// </remarks>
/// <seealso href="https://git-scm.com/docs/git#_security">Git: security</seealso>
public static class GitReads
{
    /// <summary>
    /// Every configuration key that names a program a filter or diff driver runs: a filter's clean, smudge and
    /// process, and a diff driver's textconv and command, as git's extended regular expression. <c>filter.a.clean</c>
    /// and <c>diff.my.driver.textconv</c> match; <c>merge.a.driver</c> and <c>filter.a.required</c> don't.
    /// </summary>
    public const string DriverProgramKeys = @"^(filter\..+\.(clean|smudge|process)|diff\..+\.(textconv|command))$";

    /// <summary>The arguments that list the driver programs the configuration names, one key a line.</summary>
    public static IReadOnlyList<string> ListDriverPrograms { get; } =
        ["config", "--name-only", "--get-regexp", DriverProgramKeys];

    /// <summary>Git's exit code from <c>config --get-regexp</c> when no key matches.</summary>
    private const int NoKeyMatches = 1;

    /// <summary>The switches every read starts with: no file monitor, and no program that checks a signature.</summary>
    public static IReadOnlyList<string> Switches { get; } =
        ["-c", "core.fsmonitor=false", "-c", "log.showSignature=false"];

    /// <summary>What a diff-shaped read adds after its command: no external diff, and no textconv.</summary>
    public static IReadOnlyList<string> NoDiffPrograms { get; } = ["--no-ext-diff", "--no-textconv"];

    /// <summary>
    /// Git takes no optional lock, so a status never rewrites the index on its own, and the repository's
    /// <c>post-index-change</c> hook never runs on a read.
    /// </summary>
    public static IReadOnlyDictionary<string, string> NoOptionalLocks { get; } =
        new Dictionary<string, string> { ["GIT_OPTIONAL_LOCKS"] = "0" };

    /// <summary>Git listed the keys, or said plainly that none is set; anything else is an error.</summary>
    public static bool ListedOrNone(int exitCode, string output) =>
        exitCode == 0 || (exitCode == NoKeyMatches && string.IsNullOrWhiteSpace(output));

    /// <summary>Each driver program git listed, passed empty as its own argument, so it has nothing to run.</summary>
    public static IEnumerable<string> Blanked(string listed) =>
        listed.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .SelectMany(key => new[] { "-c", $"{key}=" });
}
