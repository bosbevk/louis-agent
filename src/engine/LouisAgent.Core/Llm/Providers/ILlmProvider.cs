using LouisAgent.Core.Llm.ToolChoice;
using LouisAgent.Core.Config;
using LouisAgent.Core.Llm.Caching;
using LouisAgent.Core.Llm.Thinking;
using LouisAgent.Core.Llm.Failures;
using LouisAgent.Core.Llm.ToolSearch;
using LouisAgent.Core.Llm.UsageMapping;
using Microsoft.Extensions.AI;

namespace LouisAgent.Core.Llm.Providers;

/// <summary>
/// One model provider as the engine sees it: its name in a profile's <c>Provider</c>, how to build its client, and
/// what it does differently about usage, caching, thinking, tool search and failures. Each lives in its own library on
/// core, and a host hands the ones it wants in; core itself ships no SDK.
/// </summary>
/// <remarks>
/// Strategy (Gang of Four), the shape ADR 0003 names: where providers differ, one interface with an implementation
/// per provider, picked by name in <see cref="LlmClientFactory"/>, and nothing else in core branches on a provider's
/// name. The defaults are the contract's: a provider with nothing special to say about usage or caching says nothing.
/// </remarks>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0003-provider-strategies.md">ADR 0003: provider strategies</seealso>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0092-a-project-holds-what-is-reused-together.md">ADR 0092: a project holds what is reused together</seealso>
public interface ILlmProvider
{
    /// <summary>The name a profile's <c>Provider</c> picks it by, compared without case.</summary>
    string Name { get; }

    /// <summary>The SDK's chat client for these settings; refuses settings it can't work with.</summary>
    IChatClient Create(LlmOptions options);

    /// <summary>How this provider reports its token counts; the standard fields unless it says otherwise.</summary>
    IUsageMapper CreateUsageMapper() => new StandardUsageMapper();

    /// <summary>
    /// How a prompt is marked for this provider's cache when caching is on; none unless it has a cache.
    /// </summary>
    IPromptCachingStrategy CreatePromptCaching(LlmOptions options) => NoPromptCaching.Instance;

    /// <summary>
    /// What a chat resumed on moved tools does with its saved thinking; stripping it, which every provider takes,
    /// unless this one can do better.
    /// </summary>
    IStaleThinking CreateStaleThinking(LlmOptions options) => StripStaleThinking.Instance;

    /// <summary>
    /// How this model is asked for a tool its answer owes; made to call it, unless the model refuses that.
    /// </summary>
    IOwedToolChoice CreateOwedToolChoice(LlmOptions options) => ForcedToolChoice.Instance;

    /// <summary>
    /// How a chat's tools wait to be found on this provider; none unless it can load a tool on demand.
    /// </summary>
    IToolSearch CreateToolSearch(LlmOptions options) => NoToolSearch.Instance;

    /// <summary>
    /// How this provider names its failures: which are worth asking again and which are an account limit; none
    /// unless it says.
    /// </summary>
    IModelFailures CreateFailures(LlmOptions options) => NoModelFailures.Instance;
}
