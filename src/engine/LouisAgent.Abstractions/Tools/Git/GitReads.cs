namespace LouisAgent.Abstractions.Tools.Git;

/// <summary>
/// What turns a git read into only a read: no file monitor, no signature check, no submodule's own files, and no
/// optional lock. Whoever runs a git read asks it, and <see cref="GitSettings"/> for the programs to turn off.
/// </summary>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0141-one-process-owns-the-skills.md">ADR 0141: one process owns the skills</seealso>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0028-packs-stay-convertible-to-mcp.md">ADR 0028: packs stay convertible to MCP</seealso>
/// <seealso href="https://git-scm.com/docs/git#_security">Git: security</seealso>
public static class GitReads
{
    /// <summary>The variable each blanked key takes its empty value from.</summary>
    internal const string EmptyValue = "GIT_READ_EMPTY";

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
    /// What keeps a diff's headers as git documents them, whatever the configuration says: no colour, and <c>a/</c>
    /// and <c>b/</c> before the names. Whoever reads a file's name from a header relies on it.
    /// </summary>
    private static readonly string[] DocumentedHeaders = ["--no-color", "--src-prefix=a/", "--dst-prefix=b/"];

    /// <summary>
    /// What a diff-shaped read adds after its command: no external diff, no textconv, no submodule's files, and
    /// headers no configuration changes.
    /// </summary>
    public static IReadOnlyList<string> DiffOptions { get; } =
        ["--no-ext-diff", "--no-textconv", .. DocumentedHeaders, .. NoSubmoduleWorkTrees];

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

    /// <summary>
    /// The commit a reference stands for, as git's own suffix asks for it: a branch gives its last one, a tag the one
    /// it names.
    /// </summary>
    /// <seealso href="https://git-scm.com/docs/gitrevisions">Git: naming a revision</seealso>
    public static string CommitOf(string reference) => $"{reference}^{{commit}}";
}
