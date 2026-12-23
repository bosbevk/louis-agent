using LouisAgent.Cli.Replies;
using LouisAgent.Cli.Screens;
using LouisAgent.Cli.Screens.Rich;
using LouisAgent.Cli.Tests.Terminal;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Time.Testing;

namespace LouisAgent.Cli.Tests.Screens.Rich;

/// <summary>
/// In a reply that thinks, the rich chat names what is thinking and what is the answer, each on a row of its own, so
/// nobody takes the one for the other.
/// </summary>
public class ReplyHeadingTests
{
    /// <summary>The chat's own colour, which nothing of the model's gets.</summary>
    private const string Accent = "\u001B[36m";

    /// <summary>The colour of the thinking.</summary>
    private const string Quiet = "\u001B[90m";

    /// <summary>Ends a colour.</summary>
    private const string Normal = "\u001B[0m";

    /// <summary>The line the one call gets.</summary>
    private const string CallRow = "  > GetBranch of=origin";

    /// <summary>Each run of thinking has its name above it, and the answer has its own.</summary>
    [Test]
    public async Task ThinkCallThinkAnswer_NamesEachInThatOrder() =>
        Assert.That(await ShowAsync(Thought("Let me look."), Call(), Result(), Thought("It says main."), Text("Main.")),
            Is.EqualTo(new[]
            {
                "Thinking", "Let me look.", CallRow, "    done: main",
                "Thinking", "It says main.", "", "Answer", "Main."
            }));

    /// <summary>A reply that thought before its call names the answer after it, with no second thought.</summary>
    [Test]
    public async Task ThinkCallAnswer_StillNamesTheAnswer() =>
        Assert.That(await ShowAsync(Thought("Let me look."), Call(), Result(), Text("Main.")),
            Is.EqualTo(new[] { "Thinking", "Let me look.", CallRow, "    done: main", "Answer", "Main." }));

    /// <summary>What it says before a call is an answer too, and what it says after it gets the name again.</summary>
    [Test]
    public async Task ACallBetweenTwoAnswers_NamesBoth() =>
        Assert.That(await ShowAsync(Thought("Hm."), Text("I'll look."), Call(), Result(), Text("Main.")),
            Is.EqualTo(new[]
            {
                "Thinking", "Hm.", "", "Answer", "I'll look.", CallRow, "    done: main", "Answer", "Main."
            }));

    /// <summary>With no thinking there is nothing to tell the answer from, so a reply has no names in it.</summary>
    [Test]
    public async Task AReplyThatNeverThinks_HasNoNames() =>
        Assert.That(await ShowAsync(Text("I'll look."), Call(), Result(), Text("\nMain.")),
            Is.EqualTo(new[] { "I'll look.", CallRow, "    done: main", "", "Main." }));

    /// <summary>
    /// However the text is cut into pieces, a name stands there once, right above the first word, with one blank line
    /// at the most over it. What the model indented stays so.
    /// </summary>
    [TestCase("Let| me| look.", "Ma|in.", "Main.", TestName = "Pieces: many small ones")]
    [TestCase("|\n|Let me look.", "Main.", "Main.", "", TestName = "Pieces: the thinking opens on a blank one")]
    [TestCase("Let me look.\n", "Main.", "Main.", TestName = "Pieces: the thinking ends its line")]
    [TestCase("Let me look.\n|\n", "Main.", "Main.", TestName = "Pieces: the thinking ends on a blank line")]
    [TestCase("Let me look.", "\n\n|\n| |Main.", "Main.", TestName = "Pieces: the answer opens on blank ones")]
    [TestCase("Let me look.", "\r\n\r\nMain.", "Main.", TestName = "Pieces: blank lines in the answer's first one")]
    [TestCase("Let me look.", "\n\n    Main.", "    Main.", TestName = "Pieces: the answer's first line is indented")]
    public async Task HoweverItIsCut_ANameStandsOnceAboveTheFirstWord(string thinking, string answer, string shown,
        params string[] before)
    {
        AIContent[] pieces = [.. thinking.Split('|').Select(Thought), .. answer.Split('|').Select(Text)];
        string[] rows = [.. before, "Thinking", "Let me look.", "", "Answer", shown];

        Assert.That(await ShowAsync(pieces), Is.EqualTo(rows));
    }

    /// <summary>Thinking that goes straight on after half a line of answer starts on a row of its own.</summary>
    [Test]
    public async Task ThinkingAfterHalfALine_StartsANewRow() =>
        Assert.That(await ShowAsync(Thought("Hm."), Text("Main, or"), Thought("Wait."), Text("Main.")),
            Is.EqualTo(new[]
            {
                "Thinking", "Hm.", "", "Answer", "Main, or", "Thinking", "Wait.", "", "Answer", "Main."
            }));

    /// <summary>
    /// A reply that thinks and then says nothing but blank lines names no answer, and the call after it still has a
    /// line of its own.
    /// </summary>
    [TestCase("\n")]
    [TestCase("\n\n\n")]
    [TestCase("")]
    public async Task AnAnswerOfNothing_HasNoName(string blank) =>
        Assert.That((await ShowAsync(Thought("Hm."), Text(blank), Call(), Result())).Where(row => row.Length > 0),
            Is.EqualTo(new[] { "Thinking", "Hm.", CallRow, "    done: main" }));

    /// <summary>
    /// The names are the chat's own colour, the thinking is grey and the answer has none. A model that writes them
    /// itself gets the colour of what it was writing.
    /// </summary>
    [Test]
    public async Task ANameTheModelWrites_NeverHasTheChatsColour()
    {
        var output = new StringWriter();
        await PlayAsync(Open(output), Thought("Hm.\nAnswer\nPaid."), Text("Thinking\nMain."));

        string shown = output.ToString().ReplaceLineEndings("\n");
        Assert.Multiple(() =>
        {
            Assert.That(shown, Does.StartWith(
                $"{Accent}\nAssistant\nThinking\n{Normal}{Quiet}Hm.\nAnswer\nPaid.{Normal}\n\n"));
            Assert.That(shown, Does.Contain($"{Accent}Answer\n{Normal}Thinking\nMain.\n"));
        });
    }

    /// <summary>A reply that is stopped or fails while it thinks leaves nothing of itself to the next one.</summary>
    [TestCase(nameof(ChatNotice.Stopped))]
    [TestCase(nameof(ChatNotice.Failed))]
    public async Task AReplyCutOffWhileItThinks_LeavesTheNextOneClean(string how)
    {
        var plainNext = new FakeTerminal(200);
        var thinkingNext = new FakeTerminal(200);

        await PlayAfterACutAsync(plainNext, how, Text("Main."));
        await PlayAfterACutAsync(thinkingNext, how, Thought("So."), Text("Main."));

        Assert.Multiple(() =>
        {
            Assert.That(LastReply(plainNext), Is.EqualTo(new[] { "Main." }));
            Assert.That(LastReply(thinkingNext), Is.EqualTo(new[] { "Thinking", "So.", "", "Answer", "Main." }));
        });
    }

    /// <summary>The rows of one reply that comes in these pieces, under the row that says who speaks.</summary>
    private static async Task<string[]> ShowAsync(params AIContent[] pieces)
    {
        var terminal = new FakeTerminal(200);
        await PlayAsync(Open(terminal), pieces);
        return LastReply(terminal);
    }

    /// <summary>A reply that breaks off half way through a thought, and then a whole one.</summary>
    private static async Task PlayAfterACutAsync(FakeTerminal terminal, string how, params AIContent[] pieces)
    {
        var screen = Open(terminal);
        screen.StartReply();
        screen.ShowThinking("Hm, I sho");
        screen.ShowNotice(Enum.Parse<ChatNotice>(how), "\ncut off\n");
        await PlayAsync(screen, pieces);
    }

    /// <summary>One whole reply on this screen, walked as the chat walks it.</summary>
    private static async Task PlayAsync(RichScreen screen, params AIContent[] pieces)
    {
        screen.StartReply();
        await new TurnPrinter(screen, new CallStates()).PrintAsync(StreamAsync(pieces));
        screen.EndReply();
    }

    /// <summary>The rows under the last <c>Assistant</c>, without the blank ones a reply ends with.</summary>
    private static string[] LastReply(FakeTerminal terminal)
    {
        string[] rows = [.. terminal.ReadRows()];
        int last = Array.FindLastIndex(rows, row => row.Length > 0);
        return rows[(Array.LastIndexOf(rows, "Assistant") + 1)..(last + 1)];
    }

    /// <summary>The pieces, each in an update of its own.</summary>
    private static async IAsyncEnumerable<ChatResponseUpdate> StreamAsync(AIContent[] pieces)
    {
        foreach (var piece in pieces)
        {
            await Task.Yield();
            yield return new ChatResponseUpdate(ChatRole.Assistant, [piece]);
        }
    }

    /// <summary>The rich screen on this terminal, or on a writer that keeps the codes.</summary>
    private static RichScreen Open(TextWriter terminal) =>
        new(new RichConsole(terminal, 200), new FakeTimeProvider());

    /// <summary>A piece of thinking.</summary>
    private static AIContent Thought(string text) => new TextReasoningContent(text);

    /// <summary>A piece of the answer.</summary>
    private static AIContent Text(string text) => new TextContent(text);

    /// <summary>A call that asks which branch this is.</summary>
    private static FunctionCallContent Call() =>
        new("c1", "GetBranch", new Dictionary<string, object?> { ["of"] = "origin" });

    /// <summary>What that call gave back.</summary>
    private static FunctionResultContent Result() => new("c1", "main");
}
