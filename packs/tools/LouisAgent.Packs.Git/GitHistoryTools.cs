using System.ComponentModel;
using System.Globalization;
using System.Text;
using LouisAgent.Abstractions.Tools.Git;
using LouisAgent.Abstractions.Messages;
using LouisAgent.Abstractions.Tools;
using LouisAgent.Abstractions.Tools.Audit;
using LouisAgent.Packs.Git.Messages;
using static LouisAgent.Packs.Git.Running.GitArguments;
using LouisAgent.Packs.Git.Running;

namespace LouisAgent.Packs.Git;

/// <summary>
/// The git toolset's reading of history, one of its five classes: the log, a commit, the historian's tools and the
/// repository overview. Every value from the model passes <see cref="GitArguments"/> and runs on
/// <see cref="GitRunner"/> (ADR 0004).
/// </summary>
public sealed class GitHistoryTools(GitRunner git)
{
    /// <summary>One line a commit: its short hash, date, author and subject.</summary>
    private const string HistoryFormat = "--format=%h  %ad  %an  %s";

    /// <summary>The most commits a history read returns.</summary>
    private const int MostCommits = 100;

    /// <summary>The latest commits, one line each.</summary>
    [Description(
        """
        Return the most recent commits as a one-line-per-commit summary of hash and message (git log --oneline). Read-only, and does not show the full diff of each commit — use ShowCommit for that on a specific commit. The count parameter caps how many commits are returned (default 10); raise it for a longer history or lower it to save context.
        """)]
    [ToolEffect(ReadOnly = true, Idempotent = true, OpenWorld = false)]
    public string GetLog(
        [Description("Number of recent commits to show (default 10)")]
        int count = 10)
    {
        return git.Read(["log", "--oneline", "-n", count.ToString(CultureInfo.InvariantCulture)]);
    }

    /// <summary>One commit's message, author and the files it changed.</summary>
    [Description(
        """
        Show the full details of one commit — its message, author, and a per-file change summary, not a full diff (git show --stat) — for the given reference. Read-only. Use this to inspect a specific commit found via GetLog; use DiffStaged or DiffUnstaged instead if you want the current uncommitted changes rather than a historical commit.
        """)]
    [ToolEffect(ReadOnly = true, Idempotent = true, OpenWorld = false)]
    public string ShowCommit(
        [Description("Commit hash or reference (e.g., HEAD, HEAD~1)")] [ReadableInAudit]
        string commitRef)
    {
        return Refused(nameof(commitRef), commitRef) ??
               git.Read(["show", "--stat", .. GitReads.DiffOptions, EndOfOptions, GitReads.CommitOf(commitRef)]);
    }

    /// <summary>The branch, the remotes and the status together, for a quick look.</summary>
    [Description(
        """
        Return a combined summary of the repository — current branch, configured remotes, and working-tree status — by calling GetCurrentBranch, ListRemotes, and GetStatus together. Read-only. Use this for a quick overview instead of calling those three tools separately; call them individually if you only need one piece of information.
        """)]
    [ToolEffect(ReadOnly = true, Idempotent = true, OpenWorld = false)]
    public string GetRepositoryInfo()
    {
        var sb = new StringBuilder();
        sb.AppendLine("=== Repository Info ===");
        sb.AppendLine($"Current Branch: {git.Read(["rev-parse", "--abbrev-ref", "HEAD"])}");
        sb.AppendLine($"Remote(s): {git.Read(["remote", "-v"])}");
        sb.AppendLine($"Status:\n{git.Read(["status", "--short", .. GitReads.NoSubmoduleWorkTrees])}");
        return sb.ToString();
    }

    // ---- The historian's tools: who wrote a line, a file's history, commits by text, author or date. Every value
    // from the model is its own argument (ProcessRunner's list), and "--" ends the options, so none can become a
    // flag. ----

    /// <summary>Who last changed each line of a file, or of part of it.</summary>
    [Description(
        "Who last changed each line of a file, with the commit and date (git blame). Give a line range for part of " +
        "a long file. Read-only.")]
    [ToolEffect(ReadOnly = true, Idempotent = true, OpenWorld = false)]
    public string Blame(
        [Description("Workspace-relative file path.")] [ReadableInAudit]
        string relativePath,
        [Description("First line (default: the whole file)")]
        int startLine = 0,
        [Description("Last line (default: the whole file)")]
        int endLine = 0)
    {
        if (RefusedSecret(nameof(relativePath), relativePath) is { } secret) return secret;

        var args = new List<string>
        {
            "blame",
            "--date=short",
            "-w",
            "--no-textconv"
        };
        if (startLine > 0 && endLine >= startLine) args.AddRange(["-L", $"{startLine},{endLine}"]);
        args.AddRange(["--", relativePath]);
        return git.Read(args, GitToolMessage.GitNoCommits);
    }

    /// <summary>The commits that changed one file, across its renames.</summary>
    [Description(
        "The commits that changed one file, newest first, following renames: hash, date, author and message. " +
        "Read-only. Use ShowCommit for one commit's details.")]
    [ToolEffect(ReadOnly = true, Idempotent = true, OpenWorld = false)]
    public string FileHistory(
        [Description("Workspace-relative file path.")] [ReadableInAudit]
        string relativePath,
        [Description("How many commits (1-100, default 20)")]
        int count = 20)
    {
        string most = Math.Clamp(count, 1, MostCommits).ToString(CultureInfo.InvariantCulture);
        return git.Read(
            [
                "log", "--follow", .. GitReads.DiffOptions, "-n", most, "--date=short", HistoryFormat, "--",
                relativePath
            ],
            GitToolMessage.GitNoCommits);
    }

    /// <summary>Commits found by their words, their author or their dates.</summary>
    [Description(
        "Find commits by words in their message, by author, or by date range (any combination), newest first: hash, " +
        "date, author and message. Dates like 2026-10-01 or '2 weeks ago'. Read-only.")]
    [ToolEffect(ReadOnly = true, Idempotent = true, OpenWorld = false)]
    public string SearchCommits(
        [Description("Words in the commit message (case-insensitive), or empty")]
        string text = "",
        [Description("Author name or email (part of it), or empty")]
        string author = "",
        [Description("Only commits after this date, or empty")]
        string since = "",
        [Description("Only commits before this date, or empty")]
        string until = "",
        [Description("How many commits (1-100, default 20)")]
        int count = 20)
    {
        if (string.IsNullOrWhiteSpace(text) && string.IsNullOrWhiteSpace(author) && string.IsNullOrWhiteSpace(since) &&
            string.IsNullOrWhiteSpace(until))
            return MessageText.Format(GitToolMessage.GitSearchNeedsCriteria);

        var args = new List<string>
        {
            "log",
            "-i",
            "-n",
            Math.Clamp(count, 1, MostCommits).ToString(CultureInfo.InvariantCulture),
            "--date=short",
            HistoryFormat
        };
        if (!string.IsNullOrWhiteSpace(text)) args.Add($"--grep={text.Trim()}");
        if (!string.IsNullOrWhiteSpace(author)) args.Add($"--author={author.Trim()}");
        if (!string.IsNullOrWhiteSpace(since)) args.Add($"--since={since.Trim()}");
        if (!string.IsNullOrWhiteSpace(until)) args.Add($"--until={until.Trim()}");
        return git.Read(args, GitToolMessage.GitNoCommits);
    }
}
