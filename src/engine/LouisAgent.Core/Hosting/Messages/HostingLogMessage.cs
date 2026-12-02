using LouisAgent.Core.Hosting.Messages.Holes;
using System.ComponentModel;
using LouisAgent.Abstractions.Messages;
using LouisAgent.Core.Hosting.Messages.Holes.Llms;

namespace LouisAgent.Core.Hosting.Messages;

/// <summary>Log lines for the host's start-up and sessions, written to the console and the run file.</summary>
public enum HostingLogMessage
{
    [Description("Display currency: {Display}")]
    [Holes(typeof(DisplayCurrencyChosenHoles))]
    DisplayCurrencyChosen,

    [Description("LLM: {Llm}; tools={Tools}; thinking={Thinking}")]
    [Holes(typeof(LlmChosenHoles))]
    LlmChosen,

    [Description("A session may also name LLM profile '{Name}': {Llm}; tools={Tools}; thinking={Thinking}")]
    [Holes(typeof(SessionLlmLoadedHoles))]
    SessionLlmLoaded,

    [Description("""
        Usage ledger off: Agent:LogDirectory is not set. Set it to record token usage, or Agent:UsageLedger false to silence this.
        """)]
    LedgerOff,

    [Description("Usage ledger: {Path}")] LedgerAt,

    [Description("Loaded {Provider} (built in)")]
    [Holes(typeof(SkillFileEmbeddedHoles))]
    SkillFileEmbedded,

    [Description("""
        Toolsets {Toolsets}: {Tools} tools, a {PromptChars}-character system prompt, about {PrefixTokens} tokens of fixed prefix
        """)]
    [Holes(typeof(ToolsetProfileBuiltHoles))]
    ToolsetProfileBuilt,

    [Description("Toolsets {Toolsets}: dropped from the cache, the least recently used of {Capacity} profiles")]
    [Holes(typeof(ToolsetProfileDroppedHoles))]
    ToolsetProfileDropped,
}
