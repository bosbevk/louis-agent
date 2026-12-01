using LouisAgent.Composition.Messages;
using LouisAgent.Core.Config.Messages.Holes;
using System.ComponentModel;

namespace LouisAgent.Core.Config.Messages;

/// <summary>Exception texts for the settings area: what is wrong and how to fix it.</summary>
public enum ConfigErrorMessage
{
    [Description("Unknown LLM_CACHE '{Value}'. Use on or off.")]
    UnknownCacheSetting,

    [Description("LLM_MAX_RETRIES '{Value}' isn't a count. Use 0 or more, or leave it unset for {Default}.")]
    [Holes(typeof(UnknownMaxRetriesHoles))]
    UnknownMaxRetries,

    [Description("Unknown LLM_CACHE_TTL '{Value}'. Use 5m or 1h.")]
    UnknownCacheTtl,

    [Description("Unknown LLM_THINKING '{Value}'. Use off, low, medium or high.")]
    UnknownThinking,

    [Description("'{Key}' is not a setting name.")]
    NotASettingName,

    [Description("A setting's value is one line.")]
    SettingValueNotOneLine,

    [Description("""
        Agent:HostTimeZone '{Value}' isn't a time zone this machine knows: use an IANA name such as Europe/London, or leave it empty for the machine's own.
        """)]
    [Holes(typeof(UnknownHostTimeZoneHoles))]
    UnknownHostTimeZone,

    [Description("Agent:AgentPeers:{Name} '{Address}' isn't an http or https address.")]
    [Holes(typeof(PeerNotHttpHoles))]
    PeerNotHttp,
}
