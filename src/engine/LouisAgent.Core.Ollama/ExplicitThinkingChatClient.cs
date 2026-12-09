using Microsoft.Extensions.AI;

namespace LouisAgent.Core.Ollama;

/// <summary>
/// Tells Ollama whether to think on every request. A thinking model thinks unless it's told not to, so a request
/// that asks for no reasoning is sent with thinking off, and one that asks for an effort keeps it.
/// </summary>
public sealed class ExplicitThinkingChatClient(IChatClient inner) : DelegatingChatClient(inner)
{
    /// <summary>Sends the request with its thinking said out loud.</summary>
    public override Task<ChatResponse> GetResponseAsync(
        IEnumerable<ChatMessage> messages,
        ChatOptions? options = null,
        CancellationToken cancellationToken = default) =>
        base.GetResponseAsync(messages, Explicit(options), cancellationToken);

    /// <summary>Streams the request with its thinking said out loud.</summary>
    public override IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(
        IEnumerable<ChatMessage> messages,
        ChatOptions? options = null,
        CancellationToken cancellationToken = default) =>
        base.GetStreamingResponseAsync(messages, Explicit(options), cancellationToken);

    /// <summary>
    /// The request's options as they were when it asks for an effort; otherwise a copy with thinking off, which
    /// OllamaSharp sends as <c>think: false</c>.
    /// </summary>
    private static ChatOptions Explicit(ChatOptions? options)
    {
        if (options?.Reasoning is not null) return options;

        var off = options?.Clone() ?? new ChatOptions();
        off.Reasoning = new ReasoningOptions { Effort = ReasoningEffort.None };
        return off;
    }
}
