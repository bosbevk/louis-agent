using System.Text;
using LouisAgent.Abstractions.Logging;
using LouisAgent.Abstractions.Messages;
using LouisAgent.Abstractions.Tools;
using LouisAgent.Abstractions.Tools.Git;
using LouisAgent.Abstractions.Tools.Outcomes;
using LouisAgent.Core.Logging;
using LouisAgent.Orchestrator.Messages;
using LouisAgent.Orchestrator.Messages.Holes.BackToMain;
using LouisAgent.Orchestrator.Messages.Holes.Checks;
using LouisAgent.Orchestrator.Messages.Holes.Repository;
using Microsoft.Extensions.Logging;

namespace LouisAgent.Orchestrator.Tools;

/// <summary>
/// The service's git repository, as the orchestrator checks it: back to main between fixes, and a fix commit verified
/// against what louis-agent said it did. Git gets its arguments as a list, never through a shell (ADR 0004), and a
/// read runs no program the repository names, since the agent whose work it checks can write the repository's
/// configuration.
/// </summary>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0028-packs-stay-convertible-to-mcp.md">ADR 0028: packs stay convertible to MCP</seealso>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0004-arguments-as-data.md">ADR 0004: arguments as data</seealso>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0057-regex-is-the-last-option.md">ADR 0057: a regular expression is the last option</seealso>
internal sealed class ServiceRepository(OrchestratorOptions options, ChildAccount account)
{
    private static readonly ILogger Log = AgentLogging.For<ServiceRepository>();

    /// <summary>How long one git command may take.</summary>
    internal TimeSpan GitLimit { get; init; } = TimeSpan.FromSeconds(30);

    /// <summary>The exit code of a read that didn't run, which no check takes for git's own answer.</summary>
    private const int NotRun = -1;

    /// <summary>The characters a branch name may hold, besides letters and digits.</summary>
    private const string BranchPunctuation = "._/-";

    /// <summary>
    /// A commit hash louis-agent reported: 7 to 40 hex characters. "abc1234" passes; "--all" or "HEAD~1" doesn't, so
    /// nothing the model writes can turn into a git option.
    /// </summary>
    public static bool IsCommitHash(string commit) =>
        commit.Length is >= 7 and <= 40 && commit.All(char.IsAsciiHexDigit);

    /// <summary>
    /// A branch name louis-agent reported: up to 100 letters, digits and <c>._/-</c>, not starting with a dash.
    /// "fix/order-total-abc123" passes; "-D" or "fix x" doesn't.
    /// </summary>
    public static bool IsBranchName(string branch) =>
        branch.Length is >= 1 and <= 100 && branch[0] != '-' &&
        branch.All(c => char.IsAsciiLetterOrDigit(c) || BranchPunctuation.Contains(c));

    /// <summary>
    /// Checks out main between fixes. Leftovers of an unfinished fix are stashed, not thrown away. Nothing when main is
    /// checked out, otherwise why it couldn't be.
    /// </summary>
    public string? ReturnToMain()
    {
        if (StashLeftovers() is { } problem) return problem;
        if (Head() == options.MainBranch) return null;

        var main = Git("switch", options.MainBranch);
        if (main.ExitCode == 0) return null;
        var notCheckedOut = new CheckoutMainFailedHoles(options.MainBranch, main.Output.Trim());
        return MessageText.Format(OrchestratorToolMessage.CheckoutMainFailed, notCheckedOut);
    }

    /// <summary>
    /// Checks a fix commit against what louis-agent said: it exists, sits on the branch, which is checked out, starts
    /// at main's tip, isn't on main, changed files, and left the tree clean. The report lists each check, then
    /// VERIFIED or NOT VERIFIED.
    /// </summary>
    public (string Report, bool Ok) Verify(string commit, string branch)
    {
        var report = new StringBuilder();
        bool ok = true;

        void Check(OrchestratorToolMessage name, object? values, bool passed, string detail = "")
        {
            ok &= passed;
            string suffix = detail.Length > 0 ? $": {detail}" : "";
            report.AppendLine($"{(passed ? "PASS" : "FAIL")} {MessageText.Format(name, values)}{suffix}");
        }

        // Nothing else is worth checking for a commit that doesn't exist, or when git can't be read safely.
        string type = Read("cat-file", "-t", commit).Output.Trim();
        Check(OrchestratorToolMessage.CheckCommitExists, null, type == "commit", type);
        if (!ok) return Finish();

        string head = Head();
        string main = options.MainBranch;
        var headIs = new CheckHeadIsHoles(head);
        Check(OrchestratorToolMessage.CheckBranchCheckedOut, null, head == branch,
            MessageText.Format(OrchestratorToolMessage.CheckHeadIs, headIs));
        var onBranch = new CheckCommitOnBranchHoles(branch);
        Check(OrchestratorToolMessage.CheckCommitOnBranch, onBranch,
            Read("merge-base", "--is-ancestor", commit, branch).ExitCode == 0);
        var notOnMain = new CheckCommitNotOnMainHoles(main);
        Check(OrchestratorToolMessage.CheckCommitNotOnMain, notOnMain,
            Read("merge-base", "--is-ancestor", commit, main).ExitCode == 1);
        var fromMainTip = new CheckBranchFromMainTipHoles(main);
        Check(OrchestratorToolMessage.CheckBranchFromMainTip, fromMainTip,
            Read("merge-base", main, branch).Output.Trim() == Read("rev-parse", main).Output.Trim());

        string files = Read(["show", .. GitReads.DiffOptions, "--name-only", "--format=", commit]).Output.Trim();
        Check(OrchestratorToolMessage.CheckCommitChangesFiles, null, files.Length > 0, files.ReplaceLineEndings(", "));
        string status = Status();
        Check(OrchestratorToolMessage.CheckWorkingTreeClean, null, status.Length == 0, status.ReplaceLineEndings(", "));

        report.AppendLine(Read([
            "show", .. GitReads.DiffOptions, "--no-patch",
            "--format=author: %an <%ae>%nmessage: %s", commit
        ]).Output.Trim());
        return Finish();

        (string, bool) Finish() => (report.AppendLine(ok ? "VERIFIED" : "NOT VERIFIED").ToString(), ok);
    }

    /// <summary>Stashes a fix's leftovers, if any; nothing when that worked, otherwise why it didn't.</summary>
    private string? StashLeftovers()
    {
        if (Status().Length == 0) return null;

        string head = Head();
        var stashFor = new StashMessageHoles(head);
        var stash = Git("stash", "push", "--include-untracked", "-m",
            MessageText.Format(OrchestratorToolMessage.StashMessage, stashFor));
        var stashed = new StashedHoles(head);
        Log.Log(LogLevel.Information, OrchestratorLogMessage.Stashed, stashed, tag: "orchestrator");
        if (stash.ExitCode == 0) return null;

        var failed = new StashFailedHoles(head, stash.Output.Trim());
        return MessageText.Format(OrchestratorToolMessage.StashFailed, failed);
    }

    /// <summary>The branch that's checked out.</summary>
    private string Head() => Read("rev-parse", "--abbrev-ref", "HEAD").Output.Trim();

    /// <summary>What the working tree holds that isn't committed, one file a line; empty when it is clean.</summary>
    private string Status() => Read(["status", .. GitReads.NoSubmoduleWorkTrees, "--porcelain"]).Output.Trim();

    /// <summary>
    /// Reads the service's repository and runs no program its configuration names. When those programs can't be
    /// listed, or a setting names a secret file, the read doesn't run, and says why.
    /// </summary>
    private ProcessRunner.Result Read(params string[] args)
    {
        // Watched apart from the call: a read changes nothing, so one cut off says nothing of how far the call got.
        using var read = EffectOutcome.Watch();
        if (RefusalOf(out var settings) is { } notRun) return notRun;

        // Each driver program the configuration names, passed empty, then the read's own arguments.
        return Run([.. GitReads.Switches, .. settings.BlankedPrograms, .. args], GitReads.Environment);
    }

    /// <summary>
    /// Changes the service's repository, unless a setting names a secret file; only a fix's own run back to main does.
    /// </summary>
    private ProcessRunner.Result Git(params string[] args) => RefusalOf(out _) ?? Run(args, environment: null);

    /// <summary>
    /// Why git may not run, as a run that didn't: its configuration can't be listed, or has it read a secret file.
    /// </summary>
    private ProcessRunner.Result? RefusalOf(out GitSettings settings)
    {
        using var listing = EffectOutcome.Watch();
        var start = ProcessRunner.CreateStartInfo("git", GitSettings.Listing, options.ServiceRoot, account,
            GitReads.Environment);
        start.RedirectStandardInput = true;
        // Read apart, so that a line on git's error output is never taken for a setting.
        var listed = ProcessRunner.RunApartAsync(start, GitLimit).GetAwaiter().GetResult();
        var unreadable = new GitConfigUnreadableHoles(listed.Error.Trim());
        string? refusal = GitSettings.TryRead(listed.ExitCode, listed.Output, out settings)
            ? settings.RefusalFor(options.ServiceRoot)
            : MessageText.Format(OrchestratorToolMessage.GitConfigUnreadable, unreadable);
        return refusal is null ? null : new ProcessRunner.Result(NotRun, refusal, TimedOut: false);
    }

    /// <summary>Runs git in the service's repository, as the orchestrator's own user.</summary>
    private ProcessRunner.Result Run(IEnumerable<string> args, IReadOnlyDictionary<string, string>? environment) =>
        ProcessRunner.Run("git", args, options.ServiceRoot, GitLimit, account, environment: environment);
}
