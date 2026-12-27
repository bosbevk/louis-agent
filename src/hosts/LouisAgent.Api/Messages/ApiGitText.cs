using System.ComponentModel;
using LouisAgent.Abstractions.Messages;
using LouisAgent.Api.Messages.Holes.Git.Branches;
using LouisAgent.Api.Messages.Holes.Git.Changes;
using LouisAgent.Api.Messages.Holes.Git.Failures;
using LouisAgent.Api.Messages.Holes.Git.Merges;

namespace LouisAgent.Api.Messages;

/// <summary>
/// What the API answers the web app's git tabs: a change refused and why, a commit, a merge or a delete and how it
/// went, and a git run that failed or took too long.
/// </summary>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0009-message-text-as-enum-templates.md">ADR 0009: message text as enum templates</seealso>
public enum ApiGitText
{
    [Description("Diffs of secret files (.env, keys, certificates) aren't shown.")]
    SecretDiffHidden,

    [Description("Write a commit message.")]
    CommitMessageRequired,

    [Description("Nothing is staged: stage the changes you want to commit first.")]
    NothingStaged,

    [Description("Pass at least one path in 'paths'.")]
    PathsRequired,

    [Description("{Path}: {Reason}")]
    [Holes(typeof(PathRefusedHoles))]
    PathRefused,

    [Description("Pass the commit's 'sha' (7-40 hex characters).")]
    ShaRequired,

    [Description("No branch named '{Name}'.")]
    [Holes(typeof(NoBranchHoles))]
    NoBranch,

    [Description("'{Branch}' is the checked-out branch.")]
    [Holes(typeof(MergeCheckedOutBranchHoles))]
    MergeCheckedOutBranch,

    [Description("'{Branch}' is already merged into {Current}.")]
    [Holes(typeof(MergeAlreadyMergedHoles))]
    MergeAlreadyMerged,

    [Description("{Current} has uncommitted changes: commit, unstage or discard them in Changes before merging.")]
    [Holes(typeof(MergeUncommittedChangesHoles))]
    MergeUncommittedChanges,

    [Description("Merge branch '{Branch}' into {Current}")]
    [Holes(typeof(MergeCommitMessageHoles))]
    MergeCommitMessage,

    [Description("""
                 git has no author identity: set GIT_AUTHOR_NAME, GIT_AUTHOR_EMAIL, GIT_COMMITTER_NAME and GIT_COMMITTER_EMAIL and restart the api.
                 """)]
    MergeNoIdentity,

    [Description("Merging '{Branch}' conflicts in {Files}; the merge was aborted, nothing changed.")]
    [Holes(typeof(MergeConflictsHoles))]
    MergeConflicts,

    [Description("git could not merge '{Branch}': {Detail}")]
    [Holes(typeof(MergeFailedHoles))]
    MergeFailed,

    [Description("Merged {Branch} into {Current}: {Head}")]
    [Holes(typeof(MergedHoles))]
    Merged,

    [Description("Deleted {Branch}")]
    [Holes(typeof(BranchDeletedHoles))]
    BranchDeleted,

    [Description("Binary files differ (not shown: a secret file, or a name that can't be read)\n")]
    SecretDiffBinary,

    [Description("""
                 git has no author identity in the container: set GIT_AUTHOR_NAME, GIT_AUTHOR_EMAIL, GIT_COMMITTER_NAME and GIT_COMMITTER_EMAIL in the container's environment and restart it.
                 """)]
    CommitNoIdentity,

    [Description("git exited with code {ExitCode}.")]
    [Holes(typeof(GitExitedHoles))]
    GitExited,

    [Description("git timed out after {Seconds}s.")]
    [Holes(typeof(GitTimedOutHoles))]
    GitTimedOut,

    [Description("""
                 Not run: git's configuration couldn't be listed, so git couldn't be kept from the programs and files it can name. git said: {Output}
                 """)]
    [Holes(typeof(GitConfigUnlistedHoles))]
    GitConfigUnlisted,

    [Description("Can't delete the checked-out branch.")]
    DeleteCurrentBranch,

    [Description("'{Branch}' isn't merged yet; merge it first.")]
    [Holes(typeof(BranchNotMergedHoles))]
    BranchNotMerged,
}
