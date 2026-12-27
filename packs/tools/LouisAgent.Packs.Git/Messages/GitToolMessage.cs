using LouisAgent.Packs.Git.Messages.Holes;
using System.ComponentModel;
using LouisAgent.Abstractions.Messages;

namespace LouisAgent.Packs.Git.Messages;

/// <summary>
/// What the git toolset tells the model: what went wrong and what to do instead. Each member is named for what
/// happened, its <c>[Description]</c> is the text, and its named holes are the record it names, filled by
/// <c>MessageText.Format</c>.
/// </summary>
public enum GitToolMessage
{
    [Description("No commits match.")] GitNoCommits,

    [Description("Give at least one of text, author, since or until to search the commits.")]
    GitSearchNeedsCriteria,

    [Description(
        "{Parameter} '{Value}' starts with '-': git would read it as an option, so nothing was run. Give a name, reference or path, not an option.")]
    [Holes(typeof(GitValueRefusedHoles))]
    GitValueRefused,

    [Description(
        "{Parameter} '{Value}' is a secret file (a .env file, a key, a certificate or credentials), so git did not read it. Its content is never shown.")]
    [Holes(typeof(GitValueRefusedHoles))]
    GitSecretFileRefused,

    [Description("(changes not shown: a secret file, or a name that can't be read)\n")]
    GitSecretDiffHidden,

    [Description(
        "SetConfig sets only {Allowed}; '{Key}' was not set. Other keys (core.fsmonitor, core.sshCommand, core.hooksPath, alias.*) can make git run commands. GetConfig can read any key.")]
    [Holes(typeof(GitConfigKeyRefusedHoles))]
    GitConfigKeyRefused,

    [Description(
        "{Parameter} '{Value}' is a refspec, not a branch name: '+' would force the push and ':' would push to or delete another ref. Give the branch name alone, and use force for a forced push.")]
    [Holes(typeof(GitRefspecRefusedHoles))]
    GitRefspecRefused,

    [Description("[Timeout] Git command exceeded {Seconds}s limit.")]
    [Holes(typeof(GitTimeoutHoles))]
    GitTimeout,

    [Description(
        "Not run: git's configuration couldn't be read, so git couldn't be kept from the programs and files it can name. Git said: {Output}")]
    [Holes(typeof(GitConfigUnreadableHoles))]
    GitConfigUnreadable,

    [Description("No uncommitted changes.")]
    NoUncommittedChanges,

    [Description("Uncommitted changes found:\n{Status}")]
    [Holes(typeof(UncommittedChangesHoles))]
    UncommittedChanges,
}
