using LouisAgent.Core.Llm.UsageMapping;
using LouisAgent.Core.Llm;
using LouisAgent.Core.Llm.ToolChoice;
using Microsoft.Extensions.AI;

namespace LouisAgent.Core.Hosting.SessionLlms;

/// <summary>
/// A model a session may name when it opens: a model profile from <c>Llm:Profiles</c>, with the client,
/// usage mapping, tool support and thinking its provider needs, built by the same <see cref="ILlmClientFactory"/> as
/// the instance's own model, and the way this model is asked for a tool its answer owes.
/// </summary>
/// <param name="Name">The profile's name, as under <c>Llm:Profiles</c> and in a session's <c>llm</c>.</param>
public sealed record SessionLlm(
    string Name,
    IChatClient Client,
    bool SupportsTools = true,
    IUsageMapper? UsageMapper = null,
    ReasoningEffort? Thinking = null,
    IOwedToolChoice? OwedToolChoice = null)
{
    /// <summary>The model the profile names, whose own prompt files a session on it reads; none when unknown.</summary>
    public string? Model { get; init; }
}
