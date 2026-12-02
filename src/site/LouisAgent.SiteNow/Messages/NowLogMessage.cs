using System.ComponentModel;
using LouisAgent.Abstractions.Messages;
using LouisAgent.SiteNow.Messages.Holes;

namespace LouisAgent.SiteNow.Messages;

/// <summary>The /now reader's log lines, written to stderr by the host that reads GitHub.</summary>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0009-message-text-as-enum-templates.md">ADR 0009: message text as enum templates</seealso>
public enum NowLogMessage
{
    [Description(
        """
        GitHub couldn't be read, so /now keeps the last report it read, if any, and asks again at {AskAgainAt}: {Reason}
        """)]
    [Holes(typeof(GitHubUnreadHoles))]
    GitHubUnread,

    [Description(
        """
        GitHub still had commits after {Pages} pages, so /now keeps only the newest {Commits} of the last three weeks
        """)]
    [Holes(typeof(CommitsCutShortHoles))]
    CommitsCutShort,
}
