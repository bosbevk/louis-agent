using System.ComponentModel;
using LouisAgent.Abstractions.Tools.Git;
using LouisAgent.Abstractions.Messages;
using LouisAgent.Abstractions.Tools;
using LouisAgent.Abstractions.Tools.Audit;
using LouisAgent.Packs.Git.Messages;
using LouisAgent.Packs.Git.Messages.Holes;
using static LouisAgent.Packs.Git.Running.GitArguments;
using LouisAgent.Packs.Git.Running;

namespace LouisAgent.Packs.Git;

/// <summary>
/// The git toolset's working tree and index, one of its five classes: status, staging, commits, diffs, discards, the
/// stash. Every value from the model passes <see cref="GitArguments"/> and runs on <see cref="GitRunner"/> (ADR 0004).
/// </summary>
public sealed class GitChangeTools(GitRunner git)
{
    /// <summary>What is staged, changed and untracked, in short.</summary>
    [Description(
        "Return the working tree's current state — staged, unstaged, and untracked files — in git's compact one-line-per-file format (git status --short). Read-only; it does not stage or discard anything. Call this before Stage, Commit, or DiscardUnstaged to see exactly what will be affected, and use HasUncommittedChanges instead if you only need a yes/no answer rather than the full file list.")]
    [ToolEffect(ReadOnly = true, Idempotent = true, OpenWorld = false)]
    public string GetStatus()
    {
        return git.Read(["status", "--short", .. GitReads.NoSubmoduleWorkTrees]);
    }

    /// <summary>Whether anything is left uncommitted, and which files if so.</summary>
    [Description(
        "Check whether the working tree has any staged or unstaged changes (git status --porcelain), returning a plain yes/no-style message along with the changed files if any exist. Read-only. Use this instead of GetStatus when you only need to know whether there's anything uncommitted, not the full detailed status.")]
    [ToolEffect(ReadOnly = true, Idempotent = true, OpenWorld = false)]
    public string HasUncommittedChanges()
    {
        string status = git.Read(["status", "--porcelain", .. GitReads.NoSubmoduleWorkTrees],
            whenEmpty: GitToolMessage.NoUncommittedChanges);
        var changed = new UncommittedChangesHoles(status);
        return status == MessageText.Format(GitToolMessage.NoUncommittedChanges)
            ? status
            : MessageText.Format(GitToolMessage.UncommittedChanges, changed);
    }

    /// <summary>Stages changes for the next commit.</summary>
    [Description(
        "Add file changes to the index so they will be included in the next commit (git add). Pass a specific path to stage just that file, or the default '.' to stage every change in the workspace. This does not create a commit by itself — follow with Commit; use Unstage to reverse a staging mistake before committing.")]
    [ToolEffect(Destructive = true, Idempotent = false, OpenWorld = true)]
    public string Stage(
        [Description("File path(s) to stage (use '.' for all changes)")] [ReadableInAudit]
        string pathSpec = ".")
    {
        return Refused(nameof(pathSpec), pathSpec) ?? git.Run(["add", "--", pathSpec]);
    }

    /// <summary>Takes files out of the next commit and keeps their changes.</summary>
    [Description(
        "Remove files from the index without discarding their changes (git reset). Pass a specific path to unstage just that file, or the default '.' to unstage everything currently staged. The file's actual content is untouched — the changes just move back to unstaged; use DiscardUnstaged instead if you want to throw the changes away entirely, not just unstage them.")]
    [ToolEffect(Destructive = true, Idempotent = false, OpenWorld = true)]
    public string Unstage(
        [Description("File path(s) to unstage (use '.' for all staged changes)")] [ReadableInAudit]
        string pathSpec = ".")
    {
        return Refused(nameof(pathSpec), pathSpec) ?? git.Run(["reset", "--", pathSpec]);
    }

    /// <summary>Commits what is staged, with the message given.</summary>
    [Description(
        "Create a commit from whatever is currently staged, using the given message. It does not stage anything itself — run Stage first, or the commit will fail or be empty if nothing is staged. Use AmendCommit instead if you want to fold new changes into the previous commit rather than creating a new one.")]
    [ToolEffect(Destructive = true, Idempotent = false, OpenWorld = true)]
    public string Commit(
        [Description("Commit message")] string message)
    {
        return git.Run(["commit", "-m", message]);
    }

    /// <summary>Rewrites the last commit with what is staged now.</summary>
    [Description(
        "Rewrite the most recent commit to include whatever is currently staged (git commit --amend). By default (noEdit: true) the original commit message is kept unchanged; set noEdit: false to open the message for editing instead. This rewrites commit history — only use it on a commit that has not been pushed yet, or on a branch where force-pushing a rewritten history is expected.")]
    [ToolEffect(Destructive = true, Idempotent = false, OpenWorld = true)]
    public string AmendCommit(
        [Description("If true, keep the previous commit message; if false, allow editing")] [ReadableInAudit]
        bool noEdit = true)
    {
        return git.Run(noEdit ? ["commit", "--amend", "--no-edit"] : ["commit", "--amend"]);
    }

    /// <summary>The changes not staged yet, for one file or all.</summary>
    [Description(
        "Show the diff between the working tree and the index — changes that have not yet been staged (git diff). Pass a file path to scope the diff to one file, or leave it empty for the whole workspace. Use DiffStaged instead to see changes that are staged and about to be committed, not the unstaged ones.")]
    [ToolEffect(ReadOnly = true, Idempotent = true, OpenWorld = false)]
    public string DiffUnstaged(
        [Description("Optional file path to show diff for a specific file")] [ReadableInAudit]
        string filePath = "")
    {
        if (string.IsNullOrWhiteSpace(filePath)) return git.ReadPatch(["diff", .. GitReads.DiffOptions]);
        return Refused(nameof(filePath), filePath) ?? RefusedSecret(nameof(filePath), filePath) ??
            git.ReadPatch(["diff", .. GitReads.DiffOptions, "--", filePath]);
    }

    /// <summary>The changes staged for the next commit, for one file or all.</summary>
    [Description(
        "Show the diff between the index and the last commit — changes that are staged and will be included in the next commit (git diff --cached). Pass a file path to scope the diff to one file, or leave it empty for everything staged. Use DiffUnstaged instead to see changes that have not been staged yet.")]
    [ToolEffect(ReadOnly = true, Idempotent = true, OpenWorld = false)]
    public string DiffStaged(
        [Description("Optional file path to show diff for a specific file")] [ReadableInAudit]
        string filePath = "")
    {
        if (string.IsNullOrWhiteSpace(filePath))
            return git.ReadPatch(["diff", "--cached", .. GitReads.DiffOptions]);
        return Refused(nameof(filePath), filePath) ?? RefusedSecret(nameof(filePath), filePath) ??
            git.ReadPatch(["diff", "--cached", .. GitReads.DiffOptions, "--", filePath]);
    }

    /// <summary>Throws away the changes not staged, for good.</summary>
    [Description(
        "Permanently discard unstaged changes in the working directory, reverting the given files back to their last-committed state (git checkout --). This cannot be undone — the discarded edits are not recoverable afterward. Pass a specific path to discard just that file, or the default '.' to discard every unstaged change in the workspace; it does not touch staged changes, so run Unstage first if those need discarding too.")]
    [ToolEffect(Destructive = true, Idempotent = false, OpenWorld = true)]
    public string DiscardUnstaged(
        [Description("File path(s) to discard (use '.' for all changes)")] [ReadableInAudit]
        string pathSpec = ".")
    {
        return Refused(nameof(pathSpec), pathSpec) ?? git.Run(["checkout", "--", pathSpec]);
    }

    /// <summary>Makes the working tree and the index match a commit, throwing away every change since.</summary>
    [Description(
        "Reset the working directory and index to match a given commit or branch, discarding both staged and unstaged changes (git reset --hard). This is destructive and cannot be undone through this tool — uncommitted work matching the reset range is lost. Defaults to resetting to HEAD, discarding all local modifications while staying on the same commit; pass a different target to also move the branch pointer itself.")]
    [ToolEffect(Destructive = true, Idempotent = false, OpenWorld = true)]
    public string ResetHard(
        [Description("Commit/branch to reset to (default HEAD)")] [ReadableInAudit]
        string target = "HEAD")
    {
        return Refused(nameof(target), target) ?? git.Run(["reset", "--hard", EndOfOptions, target]);
    }

    /// <summary>Puts every change aside in the stash and leaves a clean tree.</summary>
    [Description(
        "Save all staged and unstaged changes to the stash and restore a clean working directory (git stash, or git stash push with a message when one is given). Use this to temporarily set aside in-progress work, for example before switching branches. Use ApplyStash to bring the changes back later; use Commit instead if you actually want to save the changes into history rather than set them aside.")]
    [ToolEffect(Destructive = true, Idempotent = false, OpenWorld = true)]
    public string Stash(
        [Description("Optional description for the stash")]
        string message = "")
    {
        return string.IsNullOrWhiteSpace(message)
            ? git.Run(["stash"])
            : git.Run(["stash", "push", "-m", message]);
    }

    /// <summary>What is in the stash.</summary>
    [Description(
        "List all stashed changes with their index and description (git stash list). Read-only. Use the stashRef values shown here, such as stash@{0}, as the argument to ApplyStash.")]
    [ToolEffect(ReadOnly = true, Idempotent = true, OpenWorld = false)]
    public string ListStashes()
    {
        return git.Read(["stash", "list"]);
    }

    /// <summary>Brings a stashed change back, keeping it in the stash or popping it.</summary>
    [Description(
        "Restore a previously stashed change into the working directory (git stash apply, or git stash pop when pop is true). With pop: false (default) the stash entry is kept in the stash list after applying, so it can be applied again later; with pop: true the entry is removed once applied. Defaults to the most recent stash (stash@{0}) — use ListStashes first to find the reference for an older one.")]
    [ToolEffect(Destructive = true, Idempotent = false, OpenWorld = true)]
    public string ApplyStash(
        [Description("Stash reference (e.g., stash@{0}); if empty, applies most recent")] [ReadableInAudit]
        string stashRef = "stash@{0}",
        [Description("If true, pop (remove) the stash; if false, just apply")] [ReadableInAudit]
        bool pop = false)
    {
        return Refused(nameof(stashRef), stashRef) ?? git.Run(["stash", pop ? "pop" : "apply", EndOfOptions, stashRef]);
    }
}
