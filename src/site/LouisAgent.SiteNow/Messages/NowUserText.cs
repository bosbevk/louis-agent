using System.ComponentModel;

namespace LouisAgent.SiteNow.Messages;

public enum NowUserText
{
    [Description(
        """
        The project status couldn't be read yet, so there is no report of what we're busy with. Try again in a few minutes.
        """)]
    NoReportYet,
}
