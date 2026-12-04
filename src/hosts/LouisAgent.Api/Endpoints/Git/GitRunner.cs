using System.Diagnostics;
using LouisAgent.Abstractions.Messages;
using LouisAgent.Abstractions.Tools;
using LouisAgent.Abstractions.Tools.Git;
using LouisAgent.Api.Config.Limits;
using LouisAgent.Api.Contracts;
using LouisAgent.Api.Endpoints.Git.Output;
using LouisAgent.Api.Messages;
using LouisAgent.Api.Messages.Holes.Git.Failures;
using LouisAgent.Core.Agent;
using Microsoft.AspNetCore.Http.HttpResults;

namespace LouisAgent.Api.Endpoints.Git;

/// <summary>
/// Runs git for an endpoint, with its arguments as a list and never through a shell, within the host's wait; cuts a
/// diff at the host's length; and answers a failed run in the API's error shape (<c>git_error</c>).
/// </summary>
/// <remarks>
/// Fowler's Combine Functions into Class: the run and the cut share the host's limits, so the runner holds them
/// once and the handlers ask it, rather than every call passing the limits along.
/// </remarks>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0004-arguments-as-data.md">ADR 0004: arguments as data</seealso>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0141-one-process-owns-the-skills.md">ADR 0141: one process owns the skills</seealso>
/// <seealso href="https://refactoring.com/catalog/combineFunctionsIntoClass.html">Combine Functions into Class</seealso>
/// <param name="limits">The API's limits: how long git may run and how much of a diff is sent.</param>
internal sealed class GitRunner(ApiLimits limits)
{
    /// <summary>A patch with secret files' content dropped, cut at the host's diff length.</summary>
    internal (string Diff, bool Truncated) SafeDiff(string patch) => Cut(GitOutputParser.Scrub(patch));

    /// <summary>A diff cut at the host's length, and whether it was.</summary>
    internal (string Diff, bool Truncated) Cut(string diff) =>
        diff.Length > limits.DiffCharacters ? (diff[..limits.DiffCharacters], true) : (diff, false);

    /// <summary>A failed git run as the API's error: what git said, or its exit code when it said nothing.</summary>
    internal static JsonHttpResult<ApiError> GitError(GitResult result)
    {
        if (!string.IsNullOrWhiteSpace(result.Error)) return ApiErrors.GitFailed(result.Error.Trim());
        var exited = new GitExitedHoles(result.ExitCode);
        return ApiErrors.GitFailed(MessageText.Format(ApiGitText.GitExited, exited));
    }

    /// <summary>
    /// Runs a git read that runs no program the repository's configuration names; when git can't list them, the read
    /// doesn't run and says why.
    /// </summary>
    internal async Task<GitResult> ReadAsync(AgentEngine engine, IEnumerable<string> args)
    {
        var listed = await RunAsync(engine, GitReads.DriverProgramListing, GitReads.Environment);
        var unlisted = new GitConfigUnlistedHoles(listed.Error.Trim());
        if (!GitReads.ListedEveryKey(listed.ExitCode, listed.Output))
            return new GitResult(-1, "", MessageText.Format(ApiGitText.GitConfigUnlisted, unlisted));

        return await RunAsync(engine, [.. GitReads.Switches, .. GitReads.BlankEach(listed.Output), .. args],
            GitReads.Environment);
    }

    /// <summary>
    /// Runs git in the workspace and hands back its exit code and what it printed; a run that takes longer than the
    /// host's wait is stopped and says so. A read goes through <see cref="ReadAsync"/>.
    /// </summary>
    internal async Task<GitResult> RunAsync(AgentEngine engine, IEnumerable<string> args,
        IReadOnlyDictionary<string, string>? environment = null)
    {
        // As the account the agent's children run as, with no host setting: the workspace is theirs to write, so a
        // hook or a program it names runs with no more rights than they have. Non-ASCII paths are reported as-is.
        // stdout and stderr are kept apart: git prints warnings (e.g. about line endings) on stderr that would corrupt
        // the porcelain and diff output.
        using var process = Process.Start(StartFor(engine, args, environment))!;
        // Git reads nothing from the host: a hook that asks for input finds it already ended.
        process.StandardInput.Close();
        var output = process.StandardOutput.ReadToEndAsync();
        var error = process.StandardError.ReadToEndAsync();
        using var timeout = new CancellationTokenSource(limits.GitTimeout);
        try
        {
            await process.WaitForExitAsync(timeout.Token);
        }
        catch (OperationCanceledException)
        {
            // Too slow: stop git and everything it started, and say how long it was given.
            process.Kill(entireProcessTree: true);
            var tooSlow = new GitTimedOutHoles((int)limits.GitTimeout.TotalSeconds);
            return new GitResult(-1, "", MessageText.Format(ApiGitText.GitTimedOut, tooSlow));
        }

        return new GitResult(process.ExitCode, await output, await error);
    }

    /// <summary>
    /// Git's start in the engine's workspace: as the account the engine's children run as, with no host setting and
    /// no input of the host's.
    /// </summary>
    internal ProcessStartInfo StartFor(AgentEngine engine, IEnumerable<string> args,
        IReadOnlyDictionary<string, string>? environment = null)
    {
        var start = ProcessRunner.CreateStartInfo("git", ["-c", "core.quotepath=false", .. args], engine.WorkspaceRoot,
            engine.ChildAccount, environment);
        start.RedirectStandardInput = true;
        return start;
    }

    /// <summary>How a git run ended: its exit code, and what it printed on each stream.</summary>
    internal sealed record GitResult(int ExitCode, string Output, string Error);
}
