using LouisAgent.Choices;

namespace LouisAgent.Abstractions.Guardrails.Frames;

/// <summary>
/// What kind of thing a framed text came from, as the frame's opening line names it by its wire name. The kinds name
/// no product, so a third party's pack takes <see cref="ToolResult"/> with its tool's name.
/// </summary>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0024-choices-are-enums.md">ADR 0024: choices are enums</seealso>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0027-engine-identities-and-packs.md">ADR 0027: engine, identities and packs</seealso>
public enum OutsideSourceKind
{
    /// <summary>A page fetched or rendered from the web.</summary>
    [WireName("web-page")] WebPage,

    /// <summary>The results of a web search.</summary>
    [WireName("search-results")] SearchResults,

    /// <summary>What another agent answered when it was asked.</summary>
    [WireName("agent-answer")] AgentAnswer,

    /// <summary>What an earlier step of a sequence answered.</summary>
    [WireName("sequence-step")] SequenceStep,

    /// <summary>What any other tool handed back.</summary>
    [WireName("tool-result")] ToolResult
}
