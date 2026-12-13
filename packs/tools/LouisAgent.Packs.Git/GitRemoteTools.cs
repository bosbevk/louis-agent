using System.ComponentModel;
using LouisAgent.Abstractions.Tools;
using LouisAgent.Abstractions.Tools.Audit;
using LouisAgent.Packs.Git.Running;
using static LouisAgent.Packs.Git.Running.GitArguments;

namespace LouisAgent.Packs.Git;

/// <summary>
/// The git toolset's remotes, one of its five classes: push, pull, fetch, and the remotes themselves. Every value from
/// the model passes <see cref="GitArguments"/>, a branch that is a refspec too, and runs on <see cref="GitRunner"/>
/// (ADR 0004).
/// </summary>
public sealed class GitRemoteTools(GitRunner git)
{
    /// <summary>Sends this branch's commits to a remote, forcing only with a lease.</summary>
    [Description(
        "Push local commits on the current branch to a remote (git push). Defaults to the origin remote and the current branch if none are specified. The force option pushes with --force-with-lease rather than a bare --force, which refuses if the remote has commits you haven't seen, but it can still overwrite a teammate's pushed work on that branch — only use it when that's clearly intended, such as after an amend or rebase on a branch nobody else is building on.")]
    [ToolEffect(Destructive = true, Idempotent = false, OpenWorld = true)]
    public string Push(
        [Description("Remote name (default 'origin')")] [ReadableInAudit]
        string remote = "origin",
        [Description("Branch name; if empty, pushes current branch")] [ReadableInAudit]
        string branch = "",
        [Description("If true, force push (dangerous!)")] [ReadableInAudit]
        bool force = false)
    {
        if ((Refused(nameof(remote), remote) ?? RefusedRefspec(nameof(branch), branch)) is { } refused) return refused;
        var args = new List<string> { "push" };
        if (force) args.Add("--force-with-lease");
        args.AddRange([EndOfOptions, remote]);
        if (!string.IsNullOrWhiteSpace(branch)) args.Add(branch);
        return git.Run(args);
    }

    /// <summary>Brings a remote's new commits into this branch.</summary>
    [Description(
        "Fetch and merge the latest commits from a remote branch into the current branch (git pull). Defaults to origin and the current branch's upstream if none are specified. This can create a merge commit or conflict if local and remote history have diverged — use Fetch instead if you want to see what's new on the remote without merging it in yet.")]
    [ToolEffect(Destructive = true, Idempotent = false, OpenWorld = true)]
    public string Pull(
        [Description("Remote name (default 'origin')")] [ReadableInAudit]
        string remote = "origin",
        [Description("Branch name; if empty, pulls current branch")] [ReadableInAudit]
        string branch = "")
    {
        if ((Refused(nameof(remote), remote) ?? RefusedRefspec(nameof(branch), branch)) is { } refused) return refused;
        var args = new List<string>
        {
            "pull",
            EndOfOptions,
            remote
        };
        if (!string.IsNullOrWhiteSpace(branch)) args.Add(branch);
        return git.Run(args);
    }

    /// <summary>Downloads what a remote has new, without touching the working tree.</summary>
    [Description(
        "Download the latest commits and refs from a remote without merging them into the current branch (git fetch). This updates the repository's view of the remote without touching the working directory. Use Pull instead if you also want those changes merged into your current branch.")]
    [ToolEffect(Destructive = true, Idempotent = false, OpenWorld = true)]
    public string Fetch(
        [Description("Remote name (default 'origin')")] [ReadableInAudit]
        string remote = "origin")
    {
        return Refused(nameof(remote), remote) ?? git.Run(["fetch", EndOfOptions, remote]);
    }

    /// <summary>Where a remote points.</summary>
    [Description(
        "Return the URL configured for a remote (git remote get-url). Defaults to origin. Read-only; use AddRemote to add a new remote.")]
    [ToolEffect(ReadOnly = true, Idempotent = true, OpenWorld = false)]
    public string GetRemoteUrl(
        [Description("Remote name (default 'origin')")] [ReadableInAudit]
        string remoteName = "origin")
    {
        return Refused(nameof(remoteName), remoteName) ?? git.Read(["remote", "get-url", EndOfOptions, remoteName]);
    }

    /// <summary>The remotes and their addresses.</summary>
    [Description("List all configured remotes and their fetch/push URLs (git remote -v). Read-only.")]
    [ToolEffect(ReadOnly = true, Idempotent = true, OpenWorld = false)]
    public string ListRemotes()
    {
        return git.Read(["remote", "-v"]);
    }

    /// <summary>Adds a remote by name and address, never over one already there.</summary>
    [Description(
        "Add a new remote with the given name and URL (git remote add). Fails if a remote with that name already exists. Use GetRemoteUrl or ListRemotes first to check what's already configured.")]
    [ToolEffect(Destructive = true, Idempotent = false, OpenWorld = true)]
    public string AddRemote(
        [Description("Name for the remote (e.g., 'origin')")] [ReadableInAudit]
        string name,
        [Description("URL for the remote")] string url)
    {
        return Refused(nameof(name), name) ??
               Refused(nameof(url), url) ?? git.Run(["remote", "add", EndOfOptions, name, url]);
    }
}
