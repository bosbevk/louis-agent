using Microsoft.Extensions.AI;

namespace LouisAgent.Core.Llm.Caching;

/// <summary>
/// Sends requests as they are: for Ollama, for OpenAI-compatible endpoints, which cache long prefixes on their own,
/// and for a profile whose <c>Cache</c> is off.
/// </summary>
public sealed class NoPromptCaching : IPromptCachingStrategy
{
    /// <summary>The one instance: it holds nothing of its own.</summary>
    public static readonly NoPromptCaching Instance = new();

    /// <summary>The request, unmarked.</summary>
    public (IEnumerable<ChatMessage> Messages, ChatOptions? Options) Prepare(IEnumerable<ChatMessage> messages,
        ChatOptions? options) =>
        (messages, options);
}
