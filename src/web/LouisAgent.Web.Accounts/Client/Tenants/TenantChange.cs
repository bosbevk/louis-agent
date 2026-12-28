using LouisAgent.Choices;

namespace LouisAgent.Web.Accounts.Client.Tenants;

/// <summary>How a person came to be in another tenant: all that a page tells the next one over a fresh load.</summary>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0024-choices-are-enums.md">ADR 0024: choices are enums</seealso>
public enum TenantChange
{
    /// <summary>They picked it themselves.</summary>
    [WireName("switched")] Switched,

    /// <summary>The one they were in is no longer theirs, and what they were sending there wasn't sent.</summary>
    [WireName("by-itself")] ByItself
}
