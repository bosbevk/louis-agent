using System.ComponentModel;
using LouisAgent.Abstractions.Messages;
using LouisAgent.Orchestrator.Messages.Holes.Answers;
using LouisAgent.Orchestrator.Messages.Holes.BackToMain;
using LouisAgent.Orchestrator.Messages.Holes.FixRequests;
using LouisAgent.Orchestrator.Messages.Holes.Repository;
using LouisAgent.Orchestrator.Messages.Holes.Runs;

namespace LouisAgent.Orchestrator.Messages;

/// <summary>What the orchestrator's tools return to its model, and the messages they send louis-agent.</summary>
public enum OrchestratorToolMessage
{
    [Description("Error: unknown error id '{ErrorId}'.")]
    [Holes(typeof(UnknownErrorIdHoles))]
    UnknownErrorId,

    [Description("Error: a fix for {ErrorId} was already requested; verify that one instead.")]
    [Holes(typeof(FixAlreadyRequestedHoles))]
    FixAlreadyRequested,

    [Description("Error: can't start the fix: {Reason}")]
    [Holes(typeof(FixCannotStartHoles))]
    FixCannotStart,

    [Description("Error: commit must be 7-40 hexadecimal characters.")]
    InvalidCommitHash,

    [Description("Error: invalid branch name.")]
    InvalidBranchName,

    [Description("Error: unknown method '{Method}'. Known: {Known}.")]
    [Holes(typeof(UnknownMethodHoles))]
    UnknownMethod,

    [Description("Escalated {ErrorId} to the {Team} team.")]
    [Holes(typeof(EscalatedHoles))]
    Escalated,

    [Description("Acknowledged {ErrorId}; no action.")]
    [Holes(typeof(AcknowledgedHoles))]
    Acknowledged,

    [Description("commit exists")]
    CheckCommitExists,

    [Description("fix branch is checked out")]
    CheckBranchCheckedOut,

    [Description("HEAD is {Branch}")]
    [Holes(typeof(CheckHeadIsHoles))]
    CheckHeadIs,

    [Description("commit is on {Branch}")]
    [Holes(typeof(CheckCommitOnBranchHoles))]
    CheckCommitOnBranch,

    [Description("commit is not on {Branch}")]
    [Holes(typeof(CheckCommitNotOnMainHoles))]
    CheckCommitNotOnMain,

    [Description("branch starts from the tip of {Branch}")]
    [Holes(typeof(CheckBranchFromMainTipHoles))]
    CheckBranchFromMainTip,

    [Description("commit changes files")]
    CheckCommitChangesFiles,

    [Description("working tree is clean")]
    CheckWorkingTreeClean,

    [Description("exit code {ExitCode}{TimedOut}\n{Output}")]
    [Holes(typeof(ExitCodeAndOutputHoles))]
    ExitCodeAndOutput,

    [Description("exit code {ExitCode}")]
    [Holes(typeof(ExitCodeHoles))]
    ExitCode,

    [Description("orchestrator: uncommitted changes left on {Branch}")]
    [Holes(typeof(StashMessageHoles))]
    StashMessage,

    [Description("could not stash the uncommitted changes on {Branch}: {Output}")]
    [Holes(typeof(StashFailedHoles))]
    StashFailed,

    [Description("""
        Not run: git's configuration couldn't be read, so this read couldn't be kept from the programs a repository can name. Git said: {Output}
        """)]
    [Holes(typeof(GitConfigUnreadableHoles))]
    GitConfigUnreadable,

    [Description("could not check out {Branch}: {Output}")]
    [Holes(typeof(CheckoutMainFailedHoles))]
    CheckoutMainFailed,

    [Description("HTTP {Status}: {Body}")]
    [Holes(typeof(HttpFailedHoles))]
    HttpFailed,

    [Description(" (timed out)")]
    TimedOutSuffix,

    [Description("Continue the fix from where you stopped. Finish with the FIX-RESULT line.")]
    ContinueFix,
}
