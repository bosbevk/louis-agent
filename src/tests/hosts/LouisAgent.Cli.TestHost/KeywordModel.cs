using System.Runtime.CompilerServices;
using Microsoft.Extensions.AI;

namespace LouisAgent.Cli.TestHost;

/// <summary>
/// A model that answers by the last word you typed, on this machine and for nothing. Five words call the paying tool,
/// each in its own way, and any other word gets a plain reply.
/// </summary>
/// <param name="name">What it says it is, which no price table lists, so what a turn cost reads as unknown.</param>
/// <param name="clock">Times what it logs; the computer's own, unless a test hands its own.</param>
public sealed class KeywordModel(string name, TimeProvider? clock = null) : IChatClient
{
    /// <summary>What a person has to know to use it.</summary>
    public const string HowToUse = """
                                   End your message with pay for a call that asks, two for two of them,
                                   long for one longer than a row, think for a reply that thinks first,
                                   or log for one that logs while it answers and while its question waits.
                                   """;

    /// <summary>The word for a reply that logs.</summary>
    private const string LogWord = "log";

    /// <summary>What it says once its calls have come back, run or not.</summary>
    private const string CallsAreBack = "That was the last call.";

    /// <summary>The spaces before a long note's last word. A screen that wraps by words would leave them out.</summary>
    private const int Gap = 300;

    /// <summary>A note whose last word changes what the call means, far behind letters two cells wide.</summary>
    private static readonly string LongNote =
        $"Lunch for the 日本語 class 👍🎉, and please read on to the very end:{new string(' ', Gap)}pay this TWICE";

    /// <summary>What it logs, in the replies that log.</summary>
    private readonly KeywordLog _log = new(clock ?? TimeProvider.System);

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

    /// <summary>The same reply as a stream, which one that logs has to be: its lines come between the pieces.</summary>
    public async IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(IEnumerable<ChatMessage> messages,
        ChatOptions? options = null, [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        // Whatever the last reply asked is answered, or was left.
        _log.Stop();
        ChatMessage[] all = [.. messages];
        if (FindWord(all) == (LogWord, false))
        {
            var pieces = _log.LogBetween(Text("This row was cut in two, "),
                Text("and a line was logged in between.\n"), Pay(5));
            foreach (var piece in pieces) yield return new ChatResponseUpdate(ChatRole.Assistant, [piece]);
        }

        var reply = await GetResponseAsync(all, options, cancellationToken);
        foreach (var update in reply.ToChatResponseUpdates()) yield return update;
    }

    /// <summary>Offers no services.</summary>
    public object? GetService(Type serviceType, object? serviceKey = null) => null;

    /// <summary>Logs nothing more.</summary>
    public void Dispose() => _log.Dispose();

    /// <summary>
    /// The word it answers to, and whether its calls have come back. Then it ends its turn, instead of making them
    /// again.
    /// </summary>
    private static (string Word, bool IsBack) FindWord(IReadOnlyList<ChatMessage> messages)
    {
        string typed = messages.LastOrDefault(message => message.Role == ChatRole.User)?.Text ?? string.Empty;
        return (FindLastWord(typed).ToLowerInvariant(), messages[^1].Role == ChatRole.Tool);
    }

    /// <summary>What it says or calls next.</summary>
    private static IList<AIContent> Answer(IReadOnlyList<ChatMessage> messages) => FindWord(messages) switch
    {
        ("think", true) => [new TextReasoningContent("The call is back, so I can answer."), Text(CallsAreBack)],
        (_, true) => [Text(CallsAreBack)],
        ("pay", _) => [Pay(5)],
        ("two", _) => [Pay(5), Pay(7)],
        ("long", _) => [Pay(5, LongNote)],
        ("think", _) => [new TextReasoningContent("They want to see me think, and then a call."), Pay(5)],
        // The stream has handed over its pieces by now.
        (LogWord, _) => [],
        _ => [Text(HowToUse)]
    };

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
