using System.ComponentModel;
using LouisAgent.Abstractions.Tools;
using LouisAgent.Abstractions.Tools.Audit;
using LouisAgent.Packs.Git.Running;
using static LouisAgent.Packs.Git.Running.GitArguments;

namespace LouisAgent.Packs.Git;

/// <summary>
/// The git toolset's branches and tags, and what joins them, one of its five classes: merge, rebase, cherry-pick. Every
/// value from the model passes <see cref="GitArguments"/> and runs on <see cref="GitRunner"/> (ADR 0004).
/// </summary>
public sealed class GitBranchTools(GitRunner git)
{
    /// <summary>The branch checked out now.</summary>
    [Description(
        "Return the name of the branch currently checked out (git rev-parse --abbrev-ref HEAD). Read-only — it does not change which branch is checked out. Use this to confirm which branch you are about to commit to or compare against before a push, merge, or branch-scoped operation; use ListBranches instead if you need to see all branches, not just the current one.")]
    [ToolEffect(ReadOnly = true, Idempotent = true, OpenWorld = false)]
    public string GetCurrentBranch()
    {
        return git.Read(["rev-parse", "--abbrev-ref", "HEAD"]);
    }

    /// <summary>The branches, the local ones or the remotes' too.</summary>
    [Description(
        "List branches in the repository (git branch). By default only local branches are shown; set all to true to also include remote-tracking branches (git branch -a). Read-only — it does not create, switch, or delete anything; use CreateBranch, SwitchBranch, or DeleteBranch for those.")]
    [ToolEffect(ReadOnly = true, Idempotent = true, OpenWorld = false)]
    public string ListBranches(
        [Description("If true, show all branches (local + remote); if false, show only local")] [ReadableInAudit]
        bool all = false)
    {
        return git.Read(all ? ["branch", "-a"] : ["branch"]);
    }

    /// <summary>Makes a branch from where we are and switches to it.</summary>
    [Description(
        "Create a new branch starting from the current HEAD and switch to it in one step (git checkout -b). There is no option to create without switching. Fails if a branch with the given name already exists; use SwitchBranch instead if the branch already exists and you just want to move onto it.")]
    [ToolEffect(Destructive = true, Idempotent = false, OpenWorld = true)]
    public string CreateBranch(
        [Description("Name for the new branch")] [ReadableInAudit]
        string branchName)
    {
        // -b's own argument: there is no --end-of-options to put it after, so the refusal alone guards it.
        return Refused(nameof(branchName), branchName) ?? git.Run(["checkout", "-b", branchName]);
    }

    /// <summary>Moves to a branch that is already there, the working tree with it.</summary>
    [Description(
        "Switch to an existing branch (git switch), changing the working tree to match that branch's state. Uncommitted changes that conflict with the switch will block it rather than being silently discarded. Use CreateBranch instead if the branch does not exist yet.")]
    [ToolEffect(Destructive = true, Idempotent = false, OpenWorld = true)]
    public string SwitchBranch(
        [Description("Name of the branch to switch to")] [ReadableInAudit]
        string branchName)
    {
        // `switch`, never `checkout`: checkout takes a name that is no branch as a file and throws its changes
        // away, and on git 2.43 refuses --end-of-options outright; switch only ever names a branch.
        return Refused(nameof(branchName), branchName) ?? git.Run(["switch", EndOfOptions, branchName]);
    }

    /// <summary>Deletes a local branch, only once it is merged unless forced.</summary>
    [Description(
        "Delete a local branch (git branch -d, or -D when force is true). The safe default (force: false) refuses to delete a branch with unmerged commits; set force: true only when you specifically intend to discard that branch's unmerged work, since it cannot be recovered afterward through this tool. This only deletes the local branch reference — it does not touch any remote branch of the same name.")]
    [ToolEffect(Destructive = true, Idempotent = false, OpenWorld = true)]
    public string DeleteBranch(
        [Description("Name of the branch to delete")] [ReadableInAudit]
        string branchName,
        [Description("If true, force delete even if not merged")] [ReadableInAudit]
        bool force = false)
    {
        return Refused(nameof(branchName), branchName) ??
               git.Run(["branch", force ? "-D" : "-d", EndOfOptions, branchName]);
    }

    /// <summary>Merges a branch or a commit into the one checked out.</summary>
    [Description(
        "Merge the given branch or commit into the current branch (git merge), creating a merge commit if the histories have diverged, or fast-forwarding if possible. Conflicting changes will leave the merge unresolved and require manual conflict resolution — this tool does not resolve conflicts itself. Use Rebase instead if you want to replay the current branch's commits on top of another branch rather than merging them together.")]
    [ToolEffect(Destructive = true, Idempotent = false, OpenWorld = true)]
    public string Merge(
        [Description("Branch name or commit to merge")] [ReadableInAudit]
        string source,
        [Description("Commit message for the merge; if empty, uses default")]
        string message = "")
    {
        if (Refused(nameof(source), source) is { } refused) return refused;
        return string.IsNullOrWhiteSpace(message)
            ? git.Run(["merge", EndOfOptions, source])
            : git.Run(["merge", "-m", message, EndOfOptions, source]);
    }

    /// <summary>Replays this branch's commits on top of another, or stops a rebase halfway.</summary>
    [Description(
        "Replay the current branch's commits on top of another branch or commit (git rebase), rewriting the current branch's history in the process. Set abort: true to cancel an in-progress rebase and return to the pre-rebase state instead of performing a new one — conflicts during a rebase will leave it in progress until resolved or aborted. Only rebase a branch that has not been pushed yet, or that nobody else is building on, since rebasing rewrites commits that may already be shared.")]
    [ToolEffect(Destructive = true, Idempotent = false, OpenWorld = true)]
    public string Rebase(
        [Description("Branch or commit to rebase onto")] [ReadableInAudit]
        string onto,
        [Description("If true, abort an in-progress rebase")] [ReadableInAudit]
        bool abort = false)
    {
        if (abort) return git.Run(["rebase", "--abort"]);
        return Refused(nameof(onto), onto) ?? git.Run(["rebase", EndOfOptions, onto]);
    }

    /// <summary>Copies one commit's changes onto this branch as a new commit.</summary>
    [Description(
        "Apply the changes from a specific commit onto the current branch as a new commit (git cherry-pick). This can conflict if the target branch doesn't have the context the commit was originally made against — conflicts are left unresolved for manual handling, same as Merge and Rebase. Use this to bring in one specific commit from another branch without merging or rebasing the whole branch.")]
    [ToolEffect(Destructive = true, Idempotent = false, OpenWorld = true)]
    public string CherryPick(
        [Description("Commit hash or reference to cherry-pick")] [ReadableInAudit]
        string commitRef)
    {
        return Refused(nameof(commitRef), commitRef) ?? git.Run(["cherry-pick", EndOfOptions, commitRef]);
    }

    /// <summary>Tags the commit we are on, with a message when one is given.</summary>
    [Description(
        "Create a tag pointing at the current commit (git tag). Without a message this creates a lightweight tag with just a name; with a message it creates an annotated tag with name, message, and tagger metadata (git tag -a). This only creates the tag locally — it is not pushed to the remote by this tool.")]
    [ToolEffect(Destructive = true, Idempotent = false, OpenWorld = true)]
    public string CreateTag(
        [Description("Tag name")] [ReadableInAudit]
        string tagName,
        [Description("Optional message for an annotated tag")]
        string message = "")
    {
        if (Refused(nameof(tagName), tagName) is { } refused) return refused;
        return string.IsNullOrWhiteSpace(message)
            ? git.Run(["tag", EndOfOptions, tagName])
            : git.Run(["tag", "-a", "-m", message, EndOfOptions, tagName]);
    }

    /// <summary>The repository's tags.</summary>
    [Description("List all tags in the repository (git tag). Read-only.")]
    [ToolEffect(ReadOnly = true, Idempotent = true, OpenWorld = false)]
    public string ListTags()
    {
        return git.Read(["tag"]);
    }

    /// <summary>Deletes a tag here; a remote's copy stays.</summary>
    [Description(
        "Delete a local tag by name (git tag -d). This only removes the tag locally — if it was already pushed to a remote, the remote copy is untouched and must be deleted separately.")]
    [ToolEffect(Destructive = true, Idempotent = false, OpenWorld = true)]
    public string DeleteTag(
        [Description("Tag name to delete")] [ReadableInAudit]
        string tagName)
    {
        return Refused(nameof(tagName), tagName) ?? git.Run(["tag", "-d", EndOfOptions, tagName]);
    }
}
