using LouisAgent.Core.Llm.ToolChoice;
using Microsoft.Extensions.AI;

namespace LouisAgent.Core.Anthropic.ToolChoice;

/// <summary>
/// For a Claude model that refuses a forced tool: asked with the turn's own options and left to choose, its tools that
/// end a turn sent strict on every request, so the call that comes is checked against the tool's schema.
/// </summary>
/// <remarks>
/// Strict goes on from the chat's first request, not only on the ask, since the tools are part of what the model
/// checks its thinking against, and a tool that changed mid-chat would fail that check.
/// </remarks>
internal sealed class StrictToolChoice : IOwedToolChoice
{
    /// <summary>The one there is; it holds nothing.</summary>
    public static readonly StrictToolChoice Instance = new();

    /// <summary>The turn's options, left to the model's choice.</summary>
    public ChatOptions Ask(ChatOptions turn, string tool) => AutoToolChoice.Instance.Ask(turn, tool);

    /// <summary>The client that sends the tools that end a turn strict.</summary>
    public IChatClient Around(IChatClient inner) => new StrictEndingChatClient(inner);
}
