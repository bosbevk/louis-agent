using LouisAgent.Abstractions.Tools.Git;
using LouisAgent.Abstractions.Messages;
using LouisAgent.Api.Contracts;
using LouisAgent.Api.Contracts.Git.Output;
using LouisAgent.Api.Contracts.Git.Replies;
using LouisAgent.Api.Contracts.Git.Requests;
using LouisAgent.Api.Contracts.Workspace;
using LouisAgent.Api.Messages;
using LouisAgent.Api.Messages.Holes.Git.Branches;
using LouisAgent.Api.Messages.Holes.Git.Failures;
using LouisAgent.Api.Messages.Holes.Git.Merges;
using LouisAgent.Core.Agent;
using Microsoft.AspNetCore.Http.HttpResults;
using static LouisAgent.Api.Endpoints.Git.GitRunner;
using static LouisAgent.Api.Endpoints.Git.Output.GitOutputParser;
using BranchesAnswer = Microsoft.AspNetCore.Http.HttpResults.Results<
    Microsoft.AspNetCore.Http.HttpResults.JsonHttpResult<LouisAgent.Api.Contracts.Git.Replies.BranchesReply>,
    Microsoft.AspNetCore.Http.HttpResults.JsonHttpResult<LouisAgent.Api.Contracts.ApiError>>;
using BranchAnswer = Microsoft.AspNetCore.Http.HttpResults.Results<
    Microsoft.AspNetCore.Http.HttpResults.JsonHttpResult<LouisAgent.Api.Contracts.Git.Replies.BranchDiffReply>,
    Microsoft.AspNetCore.Http.HttpResults.JsonHttpResult<LouisAgent.Api.Contracts.ApiError>>;

namespace LouisAgent.Api.Endpoints.Git.Branches;

/// <summary>
/// The Branches tab's routes as named methods: list the branches, show one branch's diff, merge one into the
/// checked-out branch, delete a merged one. Each checks first and stops with its error; nothing here pushes.
/// </summary>
/// <remarks>
/// A handler class per endpoint file (Introduce Parameter Object, Fowler): the routes share the git runner, which
/// keeps to the host's limits, and the framework hands each call the engine. Each returns <c>TypedResults</c> with its
/// answers declared (<c>BranchesAnswer</c>, <c>BranchAnswer</c>).
/// </remarks>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0004-arguments-as-data.md">ADR 0004: arguments as data</seealso>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0045-typed-answers-and-a-shared-contract.md">ADR 0045: typed answers and a shared contract</seealso>
/// <param name="git">Runs git within the host's wait, and cuts a diff at the host's length.</param>
internal sealed class GitBranchesHandlers(GitRunner git)
{
    /// <summary>Every branch, with how far each is ahead of and behind the checked-out one.</summary>
    public Task<BranchesAnswer> GetBranches(AgentEngine engine, CancellationToken cancellationToken) =>
        BranchesAsync(engine, cancellationToken: cancellationToken);

    /// <summary>One branch: what merging it would bring in, as its commits and its diff.</summary>
    public async Task<BranchAnswer> GetBranch(string name, AgentEngine engine, CancellationToken cancellationToken)
    {
        var branches = await GitBranchList.ReadAsync(git, engine, cancellationToken);
        if (branches.Error is { } error) return error;
        if (branches.Find(name) is not { } branch) return NoBranch(name);

        string reference = $"refs/heads/{branch.Name}";
        var log = await git.ReadAsync(engine, ["log", $"--format={CommitFormat}{Record}", $"HEAD..{reference}"],
            cancellationToken);
        if (log.ExitCode != 0) return GitError(log);
        // Three dots: what the branch changed since it split off, which is what merging it would bring in.
        var patch = await git.ReadAsync(engine, ["diff", .. GitReads.NoDiffPrograms, "-M", $"HEAD...{reference}"],
            cancellationToken);
        if (patch.ExitCode != 0) return GitError(patch);

        var (diff, truncated) = git.SafeDiff(patch.Output);
        var reply = new BranchDiffReply(branch, branches.Current, ParseCommits(log.Output), diff, truncated);
        return TypedResults.Json(reply, WorkspaceJson.Web);
    }

    /// <summary>
    /// Merges a branch into the checked-out one with a merge commit; refused for the checked-out branch, a merged one,
    /// or a working tree with uncommitted changes. A merge that fails is undone and says why.
    /// </summary>
    public async Task<BranchesAnswer> Merge(GitBranchRequest request, AgentEngine engine)
    {
        var branches = await GitBranchList.ReadAsync(git, engine);
        if (branches.Error is { } error) return error;
        if (branches.Find(request.Branch) is not { } branch) return NoBranch(request.Branch);
        if (branch.Current)
        {
            var checkedOut = new MergeCheckedOutBranchHoles(branch.Name);
            return Bad(MessageText.Format(ApiGitText.MergeCheckedOutBranch, checkedOut));
        }

        if (branch.Ahead == 0)
        {
            var merged = new MergeAlreadyMergedHoles(branch.Name, branches.Current);
            return Bad(MessageText.Format(ApiGitText.MergeAlreadyMerged, merged));
        }

        // A merge on top of uncommitted work would mix the two; untracked files are fine.
        var dirty = await git.ReadAsync(engine,
            ["status", "--porcelain", .. GitReads.NoSubmoduleWorkTrees, "--untracked-files=no"]);
        if (dirty.ExitCode != 0) return GitError(dirty);
        if (dirty.Output.Trim().Length > 0)
        {
            var uncommitted = new MergeUncommittedChangesHoles(branches.Current);
            return ApiErrors.Conflict(MessageText.Format(ApiGitText.MergeUncommittedChanges, uncommitted));
        }

        var commit = new MergeCommitMessageHoles(branch.Name, branches.Current);
        string message = MessageText.Format(ApiGitText.MergeCommitMessage, commit);
        var merge = await git.RunAsync(engine,
            ["merge", "--no-ff", "--no-edit", "-m", message, $"refs/heads/{branch.Name}"]);
        if (merge.ExitCode != 0) return await MergeFailedAsync(engine, branch, merge);

        var head = await git.ReadAsync(engine, ["log", "-1", "--format=%h %s"]);
        var done = new MergedHoles(branch.Name, branches.Current, head.Output.Trim());
        return await BranchesAsync(engine, MessageText.Format(ApiGitText.Merged, done));
    }

    /// <summary>Deletes a branch that is merged and not checked out; git itself refuses unmerged work too.</summary>
    public async Task<BranchesAnswer> DeleteBranch(string name, AgentEngine engine)
    {
        var branches = await GitBranchList.ReadAsync(git, engine);
        if (branches.Error is { } error) return error;
        if (branches.Find(name) is not { } branch) return NoBranch(name);
        if (branch.Current) return Bad(MessageText.Format(ApiGitText.DeleteCurrentBranch));
        if (branch.Ahead > 0)
        {
            var notMerged = new BranchNotMergedHoles(branch.Name);
            return Bad(MessageText.Format(ApiGitText.BranchNotMerged, notMerged));
        }

        var delete = await git.RunAsync(engine, ["branch", "-d", branch.Name]);
        if (delete.ExitCode != 0) return GitError(delete);
        var deleted = new BranchDeletedHoles(branch.Name);
        return await BranchesAsync(engine, MessageText.Format(ApiGitText.BranchDeleted, deleted));
    }

    /// <summary>The branch list, with a message saying what was just done, if anything.</summary>
    private async Task<BranchesAnswer> BranchesAsync(AgentEngine engine, string? message = null,
        CancellationToken cancellationToken = default)
    {
        var branches = await GitBranchList.ReadAsync(git, engine, cancellationToken);
        if (branches.Error is { } error) return error;
        return TypedResults.Json(new BranchesReply(branches.Current, branches.Items, message), WorkspaceJson.Web);
    }

    /// <summary>
    /// A merge git refused: it is aborted, and the answer names the conflicting files, or else what git said (a missing
    /// name and email gets the words that say how to set them).
    /// </summary>
    private async Task<JsonHttpResult<ApiError>> MergeFailedAsync(AgentEngine engine, GitBranchInfo branch,
        GitResult merge)
    {
        var unmerged = await git.ReadAsync(engine,
            ["diff", .. GitReads.NoDiffPrograms, "--name-only", "--diff-filter=U"]);
        var conflicts = unmerged.Output
            .Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        await git.RunAsync(engine, ["merge", "--abort"]);

        if (conflicts.Length > 0)
        {
            var conflicted = new MergeConflictsHoles(branch.Name, string.Join(", ", conflicts));
            return ApiErrors.Conflict(MessageText.Format(ApiGitText.MergeConflicts, conflicted));
        }

        string detail = $"{merge.Error}{merge.Output}".Trim();
        if (NoIdentity(detail)) detail = MessageText.Format(ApiGitText.MergeNoIdentity);
        var failed = new MergeFailedHoles(branch.Name, detail);
        return ApiErrors.Conflict(MessageText.Format(ApiGitText.MergeFailed, failed));
    }

    /// <summary>git said it doesn't know who is committing.</summary>
    private static bool NoIdentity(string detail) =>
        detail.Contains("Please tell me who you are", StringComparison.Ordinal)
        || detail.Contains("empty ident", StringComparison.Ordinal);

    /// <summary>The 404 for a branch that doesn't exist.</summary>
    private static JsonHttpResult<ApiError> NoBranch(string? name)
    {
        var unknown = new NoBranchHoles(name);
        return ApiErrors.NotFound(MessageText.Format(ApiGitText.NoBranch, unknown));
    }

    /// <summary>A 400 with its reason.</summary>
    private static JsonHttpResult<ApiError> Bad(string message) => ApiErrors.BadRequest(message);
}
