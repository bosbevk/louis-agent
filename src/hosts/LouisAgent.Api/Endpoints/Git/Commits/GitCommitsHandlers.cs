using LouisAgent.Abstractions.Tools.Git;
using LouisAgent.Abstractions.Messages;
using LouisAgent.Api.Contracts;
using LouisAgent.Api.Contracts.Git.Replies;
using LouisAgent.Api.Contracts.Git.Requests;
using LouisAgent.Api.Contracts.Workspace;
using LouisAgent.Api.Endpoints.Git.Changes;
using LouisAgent.Api.Endpoints.Routing;
using LouisAgent.Api.Messages;
using LouisAgent.Core.Agent;
using Microsoft.AspNetCore.Http.HttpResults;
using static LouisAgent.Api.Endpoints.Git.GitRunner;
using static LouisAgent.Api.Endpoints.Git.Output.GitOutputParser;
using CommittedAnswer = Microsoft.AspNetCore.Http.HttpResults.Results<
    Microsoft.AspNetCore.Http.HttpResults.Created<LouisAgent.Api.Contracts.Git.Replies.StatusReply>,
    Microsoft.AspNetCore.Http.HttpResults.JsonHttpResult<LouisAgent.Api.Contracts.ApiError>>;
using CommitsAnswer = Microsoft.AspNetCore.Http.HttpResults.Results<
    Microsoft.AspNetCore.Http.HttpResults.JsonHttpResult<LouisAgent.Api.Contracts.Git.Replies.CommitsReply>,
    Microsoft.AspNetCore.Http.HttpResults.JsonHttpResult<LouisAgent.Api.Contracts.ApiError>>;
using CommitAnswer = Microsoft.AspNetCore.Http.HttpResults.Results<
    Microsoft.AspNetCore.Http.HttpResults.JsonHttpResult<LouisAgent.Api.Contracts.Git.Replies.CommitReply>,
    Microsoft.AspNetCore.Http.HttpResults.JsonHttpResult<LouisAgent.Api.Contracts.ApiError>>;

namespace LouisAgent.Api.Endpoints.Git.Commits;

/// <summary>
/// The commit routes as named methods: commit what's staged, read the log across all branches, and read one commit
/// with its diff. git runs without a shell, and a secret file's diff is never returned.
/// </summary>
/// <remarks>
/// A handler class per endpoint file (Introduce Parameter Object, Fowler): the routes share the git runner, which
/// keeps to the host's limits, and the framework hands each call the engine. Each returns <c>TypedResults</c> with its
/// answers declared. A new commit answers <c>Created</c>, which writes with the app's default JSON options; for this
/// wire those are <c>WorkspaceJson.Web</c>'s, so the reply reads the same.
/// </remarks>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0039-api-routes-under-v1.md">ADR 0039: the API routes live under /v1</seealso>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0045-typed-answers-and-a-shared-contract.md">ADR 0045: typed answers and a shared contract</seealso>
/// <param name="git">Runs git within the host's wait, and cuts a diff at the host's length.</param>
internal sealed class GitCommitsHandlers(GitRunner git)
{
    /// <summary>How many commits the log shows when the web app asks for no number.</summary>
    private const int DefaultCommits = 200;

    /// <summary>The most commits one log answer holds.</summary>
    private const int MostCommits = 1000;

    /// <summary>
    /// Commits what's staged: 201 with the status after it, naming the commit in Location (ADR 0039, rule 3); 400 for
    /// no message, nothing staged, or no name and email set.
    /// </summary>
    public async Task<CommittedAnswer> Commit(GitCommitRequest request, AgentEngine engine)
    {
        if (string.IsNullOrWhiteSpace(request.Message))
            return Bad(MessageText.Format(ApiGitText.CommitMessageRequired));

        var commit = await git.RunAsync(engine, ["commit", "-m", request.Message.Trim()]);
        if (commit.ExitCode != 0) return ApiErrors.GitFailed(CommitRefused(commit));

        var head = await git.ReadAsync(engine, ["log", "-1", "--format=%h %s"]);
        var sha = await git.ReadAsync(engine, ["rev-parse", "HEAD"]);
        var read = await GitStatusRead.ReadAsync(git, engine, committed: head.Output.Trim());
        if (read.Error is { } error) return error;
        return TypedResults.Created($"{ApiMap.Version}/git/commits/{sha.Output.Trim()}", read.Reply);
    }

    /// <summary>The log across all branches, newest first, up to <paramref name="count"/> (200 by default).</summary>
    public async Task<CommitsAnswer> GetCommits(int? count, AgentEngine engine, CancellationToken cancellationToken)
    {
        int limit = Math.Clamp(count ?? DefaultCommits, 1, MostCommits);
        var log = await git.ReadAsync(engine,
            ["log", "--all", "--date-order", "-n", limit.ToString(), $"--format={CommitFormat}{Record}"],
            cancellationToken);
        // A repository without commits has no log; that's an empty list, not an error.
        if (log.ExitCode != 0 && log.Error.Contains("does not have any commits"))
            return TypedResults.Json(new CommitsReply([]), WorkspaceJson.Web);
        if (log.ExitCode != 0) return GitError(log);
        return TypedResults.Json(new CommitsReply(ParseCommits(log.Output)), WorkspaceJson.Web);
    }

    /// <summary>One commit, with its whole message and its diff; a merge shows what it brought in.</summary>
    public async Task<CommitAnswer> GetCommit(string sha, AgentEngine engine, CancellationToken cancellationToken)
    {
        if (!CommitHash().IsMatch(sha)) return Bad(MessageText.Format(ApiGitText.ShaRequired));

        // Only a commit's hash is read: a file's content has a hash too.
        string reference = GitReads.CommitOf(sha);
        var meta = await git.ReadAsync(engine, ["show", "-s", $"--format={CommitFormat}{Field}%B", reference],
            cancellationToken);
        if (meta.ExitCode != 0) return GitError(meta);
        string[] fields = meta.Output.Split(Field);
        var commit = ParseCommit(string.Join(Field, fields.Take(7)));
        string body = fields.Length > 7 ? fields[7].Trim() : "";

        // A merge commit shows what it brought in: its diff against the first parent.
        var patch = await git.ReadAsync(engine,
            ["show", .. GitReads.DiffOptions, "--format=", "-M", "--diff-merges=first-parent", "--patch", reference],
            cancellationToken);
        if (patch.ExitCode != 0) return GitError(patch);
        var (diff, truncated) = git.SafeDiff(patch.Output);
        return TypedResults.Json(new CommitReply(commit, body, diff, truncated), WorkspaceJson.Web);
    }

    /// <summary>
    /// Why git refused the commit, in the user's words for the two common cases: no name and email, nothing staged.
    /// </summary>
    private static string CommitRefused(GitResult commit)
    {
        string error = $"{commit.Error}{commit.Output}".Trim();
        if (error.Contains("Please tell me who you are", StringComparison.Ordinal)
            || error.Contains("empty ident", StringComparison.Ordinal))
            return MessageText.Format(ApiGitText.CommitNoIdentity);
        if (error.Contains("nothing to commit", StringComparison.Ordinal)
            || error.Contains("no changes added", StringComparison.Ordinal))
            return MessageText.Format(ApiGitText.NothingStaged);
        return error;
    }

    /// <summary>A 400 with its reason.</summary>
    private static JsonHttpResult<ApiError> Bad(string message) => ApiErrors.BadRequest(message);
}
