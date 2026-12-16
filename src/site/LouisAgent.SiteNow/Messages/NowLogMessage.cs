using System.ComponentModel;
using LouisAgent.Abstractions.Messages;
using LouisAgent.SiteNow.Messages.Holes;

namespace LouisAgent.SiteNow.Messages;

public enum NowLogMessage
{
    [Description(
        """
        The public work feed or commit history couldn't be read, so /now shows what it has, if anything, and asks again at {AskAgainAt}: {Reason}
        """)]
    [Holes(typeof(SourceUnreadHoles))]
    DataUnread,

    [Description(
        """
        GitHub still had commits after {Pages} pages, so /now keeps only the newest {Commits} of the last three weeks
        """)]
    [Holes(typeof(CommitsCutShortHoles))]
    CommitsCutShort,
}
