using System.Runtime.CompilerServices;
using Microsoft.Extensions.AI;

namespace LouisAgent.Cli.TestHost;

/// <summary>
/// A model that answers by the last word you typed, on this machine and for nothing. Four words call the paying tool,
/// each in its own way, and any other word gets a plain reply.
/// </summary>
/// <param name="name">What it says it is, which no price table lists, so what a turn cost reads as unknown.</param>
public sealed class KeywordModel(string name) : IChatClient
{
    /// <summary>What a person has to know to use it.</summary>
    public const string HowToUse = """
                                   End your message with pay for a call that asks, two for two of them,
                                   long for one longer than a row, or think for a reply that thinks first.
                                   """;

    /// <summary>What it says once its calls have come back, run or not.</summary>
    private const string CallsAreBack = "That was the last call.";

    /// <summary>The spaces before a long note's last word. A screen that wraps by words would leave them out.</summary>
    private const int Gap = 300;

    /// <summary>A note whose last word changes what the call means, far behind letters two cells wide.</summary>
    private static readonly string LongNote =
        $"Lunch for the 日本語 class 👍🎉, and please read on to the very end:{new string(' ', Gap)}pay this TWICE";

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
        string typed = messages.LastOrDefault(message => message.Role == ChatRole.User)?.Text ?? string.Empty;
        // Once its calls have come back it ends its turn, instead of making them again.
        bool isBack = messages[^1].Role == ChatRole.Tool;
        return (FindLastWord(typed).ToLowerInvariant(), isBack) switch
        {
            ("think", true) => [new TextReasoningContent("The call is back, so I can answer."), Text(CallsAreBack)],
            (_, true) => [Text(CallsAreBack)],
            ("pay", _) => [Pay(5)],
            ("two", _) => [Pay(5), Pay(7)],
            ("long", _) => [Pay(5, LongNote)],
            ("think", _) => [new TextReasoningContent("They want to see me think, and then a call."), Pay(5)],
            _ => [Text(HowToUse)]
        };
    }

    /// <summary>A piece of its answer.</summary>
    private static TextContent Text(string text) => new(text);

    /// <summary>The last word of a message, whatever spaces stand around it.</summary>
    private static string FindLastWord(string message) =>
        message.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries).LastOrDefault() ?? string.Empty;

    /// <summary>A call to pay the amount, with a note when there is one, under an id no other call has.</summary>
    private static FunctionCallContent Pay(int amount, string? note = null)
    {
        var arguments = new Dictionary<string, object?> { ["amount"] = amount };
        if (note is not null) arguments["note"] = note;
        return new FunctionCallContent($"{Guid.NewGuid():N}", nameof(BenchTools.Pay), arguments);
    }
}
