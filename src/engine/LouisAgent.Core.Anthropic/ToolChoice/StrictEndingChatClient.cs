using LouisAgent.Core.Agent.Turns;
using Microsoft.Extensions.AI;

namespace LouisAgent.Core.Anthropic.ToolChoice;

/// <summary>
/// Sends each request's tools that end a turn strict, and every other tool as it is. It works on a copy, so the chat's
/// options are never changed (ADR 0008).
/// </summary>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0008-history-is-append-only.md">ADR 0008: history is append-only</seealso>
internal sealed class StrictEndingChatClient(IChatClient inner) : DelegatingChatClient(inner)
{
    /// <inheritdoc />
    public override Task<ChatResponse> GetResponseAsync(IEnumerable<ChatMessage> messages,
        ChatOptions? options = null, CancellationToken cancellationToken = default) =>
        base.GetResponseAsync(messages, Marked(options), cancellationToken);

    /// <inheritdoc />
    public override IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(IEnumerable<ChatMessage> messages,
        ChatOptions? options = null, CancellationToken cancellationToken = default) =>
        base.GetStreamingResponseAsync(messages, Marked(options), cancellationToken);

    /// <summary>
    /// A copy of the options whose ending tools are strict; the options as they are when none ends a turn.
    /// </summary>
    private static ChatOptions? Marked(ChatOptions? options)
    {
        if (options?.Tools is not { Count: > 0 } tools) return options;
        if (!tools.OfType<AIFunction>().Any(TurnEnding.EndsTurn)) return options;

        ChatOptions copy = options.Clone();
        copy.Tools = [.. tools.Select(Strict)];
        return copy;
    }

    /// <summary>A tool that ends a turn, made strict; any other tool as it is.</summary>
    private static AITool Strict(AITool tool) =>
        tool is AIFunction function && TurnEnding.EndsTurn(function) ? new StrictFunction(function) : tool;
}
