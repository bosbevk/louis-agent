using LouisAgent.Composition.Messages;
using LouisAgent.Core.Config.Messages.Holes.Agent;
using LouisAgent.Core.Config.Messages.Holes.Llm;
using System.ComponentModel;

namespace LouisAgent.Core.Config.Messages;

/// <summary>Exception texts for the settings area: what is wrong and how to fix it.</summary>
public enum ConfigErrorMessage
{
    [Description("Unknown Cache '{Value}'. Use on or off.")]
    [Holes(typeof(UnknownCacheSettingHoles))]
    UnknownCacheSetting,

    [Description("Unknown CacheTtl '{Value}'. Use 5m or 1h.")]
    [Holes(typeof(UnknownCacheTtlHoles))]
    UnknownCacheTtl,

    [Description("Unknown Thinking '{Value}'. Use off, low, medium or high.")]
    [Holes(typeof(UnknownThinkingHoles))]
    UnknownThinking,

    [Description("Llm:Profile '{Name}' isn't among the profiles in Llm:Profiles ({Available}).")]
    [Holes(typeof(LlmProfileUnknownHoles))]
    LlmProfileUnknown,

    [Description("Llm:Profiles '{Name}' isn't a profile name: use lowercase letters, digits and dashes.")]
    [Holes(typeof(LlmProfileNameInvalidHoles))]
    LlmProfileNameInvalid,

    [Description("Llm:Profiles:{Name}: {Reason}")]
    [Holes(typeof(LlmProfileInvalidHoles))]
    LlmProfileInvalid,

    [Description("'{Key}' is not a setting name.")]
    [Holes(typeof(NotASettingNameHoles))]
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
