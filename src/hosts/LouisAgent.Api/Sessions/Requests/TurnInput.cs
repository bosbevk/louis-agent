using LouisAgent.Core.Agent;
using Microsoft.Extensions.AI;

namespace LouisAgent.Api.Sessions.Requests;

/// <summary>
/// What opens a turn: the person's words, which may be one of the operator's commands, or the answers they gave to
/// the chat's requests for approval, which the engine already keeps.
/// </summary>
/// <param name="Prompt">The person's words; none for the turn their answers send.</param>
internal sealed record TurnInput(string? Prompt)
{
    /// <summary>The turn the person's kept answers send.</summary>
    public static TurnInput Answers { get; } = new((string?)null);

    /// <summary>The turn the person's words open.</summary>
    public static TurnInput Of(string prompt) => new(prompt);

    /// <summary>
    /// The engine's stream for this turn, in the chat's conversation; the answers' turn hands the engine how to keep
    /// the answers before any call they approve runs.
    /// </summary>
    public IAsyncEnumerable<ChatResponseUpdate> UpdatesFrom(AgentEngine engine, Conversation conversation,
        Func<ChatMessage, CancellationToken, Task>? keepAnswersFirst, CancellationToken cancellationToken) =>
        Prompt is { } prompt
            ? engine.StreamPromptAsync(conversation, prompt, cancellationToken)
            : engine.StreamAnswersAsync(conversation, cancellationToken, keepAnswersFirst);
}
