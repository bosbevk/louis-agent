using System.Runtime.CompilerServices;
using LouisAgent.Abstractions.Messages;
using LouisAgent.Cli.TestHost.News;
using Microsoft.Extensions.AI;

namespace LouisAgent.Cli.TestHost;

/// <summary>
/// A model that answers by the last word you typed, on this machine and for nothing. Most of its words call the paying
/// tool, each in its own way, and a word it doesn't know gets a plain reply.
/// </summary>
/// <param name="name">What it says it is, which no price table lists, so what a turn cost reads as unknown.</param>
/// <param name="clock">Times what it logs and its slow reply; the computer's own, unless a test hands its own.</param>
public sealed class KeywordModel(string name, TimeProvider? clock = null) : IChatClient
{
    /// <summary>What a person has to know to use it.</summary>
    public const string HowToUse = """
                                   End your message with pay for a call that asks, two for two of them,
                                   long for one longer than a row, think for a reply that thinks first,
                                   log for one that logs while it answers and while its question waits,
                                   slow for one that takes its time, works for a while and then asks,
                                   news for lines from the program above what you type next,
                                   or gate for a question while the program counts in one line.
                                   """;

    /// <summary>The word for a reply that logs.</summary>
    private const string LogWord = "log";

    /// <summary>The word after which the program shows a line of its own again and again.</summary>
    private const string NewsWord = "news";

    /// <summary>The word for a question during which the program counts in one line.</summary>
    private const string GateWord = "gate";

    /// <summary>The word for a reply that takes its time.</summary>
    private const string SlowWord = "slow";

    /// <summary>How long a slow reply takes to come.</summary>
    public static readonly TimeSpan Slowly = TimeSpan.FromSeconds(3);

    /// <summary>What it says once its calls have come back, run or not.</summary>
    private const string CallsAreBack = "That was the last call.";

    /// <summary>The spaces before a long note's last word. A screen that wraps by words would leave them out.</summary>
    private const int Gap = 300;

    /// <summary>A note whose last word changes what the call means, far behind letters two cells wide.</summary>
    private static readonly string LongNote =
        $"Lunch for the 日本語 class 👍🎉, and please read on to the very end:{new string(' ', Gap)}pay this TWICE";

    /// <summary>What it logs, in the replies that log.</summary>
    private readonly KeywordLog _log = new(clock ?? TimeProvider.System);

    /// <summary>Times a slow reply.</summary>
    private readonly TimeProvider _clock = clock ?? TimeProvider.System;

    /// <summary>The gate that two of the words open; one that shows nothing unless given.</summary>
    public GateNews News { get; init; } = new(clock);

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
        News.Stop();
        ChatMessage[] all = [.. messages];
        if (FindWord(all).Word is SlowWord) await Task.Delay(Slowly, _clock, cancellationToken);
        if (FindWord(all) == (NewsWord, false)) News.TellEachTime();
        if (FindWord(all) == (GateWord, false)) News.TellHowOften();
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

    /// <summary>Logs nothing more, and the gate stays shut.</summary>
    public void Dispose()
    {
        _log.Dispose();
        News.Stop();
    }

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
        (SlowWord, true) when FindLastCall(messages) is nameof(BenchTools.WorkSlowly) => [Pay(5)],
        (_, true) => [Text(CallsAreBack)],
        (SlowWord, _) => [new FunctionCallContent($"{Guid.NewGuid():N}", nameof(BenchTools.WorkSlowly))],
        (NewsWord, _) => [Text(MessageText.Format(GateNewsText.GateWillOpen))],
        ("pay" or GateWord, _) => [Pay(5)],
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

    /// <summary>The tool it called last; none before its first call.</summary>
    private static string? FindLastCall(IReadOnlyList<ChatMessage> messages) =>
        messages.SelectMany(message => message.Contents).OfType<FunctionCallContent>().LastOrDefault()?.Name;

    /// <summary>A call to pay the amount, with a note when there is one, under an id no other call has.</summary>
    private static FunctionCallContent Pay(int amount, string? note = null)
    {
        var arguments = new Dictionary<string, object?> { ["amount"] = amount };
        if (note is not null) arguments["note"] = note;
        return new FunctionCallContent($"{Guid.NewGuid():N}", nameof(BenchTools.Pay), arguments);
    }
}
