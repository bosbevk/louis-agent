using System.Runtime.CompilerServices;
using Microsoft.Extensions.AI;

namespace LouisAgent.Cli.TestHost;

/// <summary>
/// A model that answers by the last word you typed, on this machine and for nothing. <c>pay</c> calls the paying tool
/// once and <c>two</c> twice, and any other word gets a plain reply.
/// </summary>
/// <param name="name">What it says it is, which no price table lists, so what a turn cost reads as unknown.</param>
public sealed class KeywordModel(string name) : IChatClient
{
    /// <summary>What a person has to know to use it.</summary>
    public const string HowToUse = "End your message with pay for one call that asks, or with two for two of them.";

    /// <summary>What it says once its calls have come back, run or not.</summary>
    private const string CallsAreBack = "That was the last call.";

    /// <summary>The whole reply at once.</summary>
    public Task<ChatResponse> GetResponseAsync(IEnumerable<ChatMessage> messages, ChatOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        var reply = new ChatResponse(new ChatMessage(ChatRole.Assistant, Answer([.. messages])))
        {
            ModelId = name,
            FinishReason = ChatFinishReason.Stop
        };
        return Task.FromResult(reply);
    }

    /// <summary>The same reply as a stream.</summary>
    public async IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(IEnumerable<ChatMessage> messages,
        ChatOptions? options = null, [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        var reply = await GetResponseAsync(messages, options, cancellationToken);
        foreach (var update in reply.ToChatResponseUpdates()) yield return update;
    }

    /// <summary>Offers no services.</summary>
    public object? GetService(Type serviceType, object? serviceKey = null) => null;

    /// <summary>Holds nothing to let go of.</summary>
    public void Dispose()
    {
    }

    /// <summary>What it says or calls next.</summary>
    private static IList<AIContent> Answer(IReadOnlyList<ChatMessage> messages)
    {
        // Its calls have come back, so it ends its turn instead of making them again.
        if (messages[^1].Role == ChatRole.Tool) return [new TextContent(CallsAreBack)];

        return FindLastWord(messages[^1].Text).ToLowerInvariant() switch
        {
            "pay" => [Pay(5)],
            "two" => [Pay(5), Pay(7)],
            _ => [new TextContent(HowToUse)]
        };
    }

    /// <summary>The last word of a message, whatever spaces stand around it.</summary>
    private static string FindLastWord(string message) =>
        message.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries).LastOrDefault() ?? string.Empty;

    /// <summary>A call to pay the amount, under an id no other call has.</summary>
    private static FunctionCallContent Pay(int amount) => new($"{Guid.NewGuid():N}", nameof(BenchTools.Pay),
        new Dictionary<string, object?> { ["amount"] = amount });
}
