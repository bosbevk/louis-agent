using System.ComponentModel;

namespace LouisAgent.SiteNow.Messages;

/// <summary>What the /now reader's failures say when they are thrown.</summary>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0009-message-text-as-enum-templates.md">ADR 0009: message text as enum templates</seealso>
public enum NowErrorMessage
{
    [Description("GitHub refused the public commit history call: the rate limit is spent until it resets.")]
    RateLimitSpent,
}
