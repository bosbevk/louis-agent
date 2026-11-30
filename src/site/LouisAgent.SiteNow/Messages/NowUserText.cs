using System.ComponentModel;

namespace LouisAgent.SiteNow.Messages;

/// <summary>What the /now route answers a page when it has no report to give.</summary>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0009-message-text-as-enum-templates.md">ADR 0009: message text as enum templates</seealso>
public enum NowUserText
{
    [Description(
        """
        GitHub couldn't be read yet, so there is no report of what we're busy with. Try again in a few minutes.
        """)]
    NoReportYet,
}
