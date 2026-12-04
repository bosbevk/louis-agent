namespace LouisAgent.Abstractions.Tools.Git;

/// <summary>
/// What turns a git read into only a read: no file monitor, no signature check, every driver program the
/// configuration names passed empty, no submodule's own files, and no optional lock. Whoever runs a git read asks it.
/// </summary>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0141-one-process-owns-the-skills.md">ADR 0141: one process owns the skills</seealso>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0028-packs-stay-convertible-to-mcp.md">ADR 0028: packs stay convertible to MCP</seealso>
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
    public static IReadOnlyList<string> DriverProgramListing { get; } =
        ["config", "--name-only", "--get-regexp", DriverProgramKeys];

    /// <summary>Git's exit code from <c>config --get-regexp</c> when no key matches.</summary>
    private const int NoKeyMatches = 1;

    /// <summary>The variable each blanked key takes its empty value from.</summary>
    private const string EmptyValue = "GIT_READ_EMPTY";

    /// <summary>
    /// The switches every read starts with: no file monitor, no program that checks a signature, and a submodule's
    /// change shown as its commits, never as a diff the submodule's own drivers make.
    /// </summary>
    public static IReadOnlyList<string> Switches { get; } =
        ["-c", "core.fsmonitor=false", "-c", "log.showSignature=false", "-c", "diff.submodule=short"];

    /// <summary>
    /// What a status adds after its command: a submodule's own files go unread, since its own configuration names
    /// programs the read never blanked, while a submodule that moved still shows.
    /// </summary>
    public static IReadOnlyList<string> NoSubmoduleWorkTrees { get; } = ["--ignore-submodules=dirty"];

    /// <summary>
    /// What a diff-shaped read adds after its command: no external diff, no textconv, and no submodule's files.
    /// </summary>
    public static IReadOnlyList<string> NoDiffPrograms { get; } =
        ["--no-ext-diff", "--no-textconv", .. NoSubmoduleWorkTrees];

    /// <summary>
    /// What a read's environment holds: no optional lock, so a status never rewrites the index and the repository's
    /// <c>post-index-change</c> hook never runs, and the empty value each blanked key takes.
    /// </summary>
    public static IReadOnlyDictionary<string, string> Environment { get; } =
        new Dictionary<string, string>
        {
            ["GIT_OPTIONAL_LOCKS"] = "0",
            [EmptyValue] = "",
        };

    /// <summary>Git listed the keys, or said plainly that none is set; anything else is an error.</summary>
    public static bool ListedEveryKey(int exitCode, string output) =>
        exitCode == 0 || (exitCode == NoKeyMatches && string.IsNullOrWhiteSpace(output));

    /// <summary>
    /// Each driver program git listed, passed empty, so it has nothing to run. Git splits <c>--config-env</c> at its
    /// last <c>=</c>, so a driver whose name holds one is blanked too, where <c>-c</c> would split inside the name.
    /// </summary>
    public static IEnumerable<string> BlankEach(string listed) =>
        listed.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(key => $"--config-env={key}={EmptyValue}");
}
