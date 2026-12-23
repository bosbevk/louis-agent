using LouisAgent.Cli.Screens;
using LouisAgent.Cli.Screens.Plain;
using LouisAgent.Cli.Screens.Rich;
using LouisAgent.Cli.TestHost;
using LouisAgent.Cli.Tests.Terminal;
using LouisAgent.Core.Agent;
using LouisAgent.Core.Agent.Approvals;
using LouisAgent.Core.Config.Limits;
using LouisAgent.Core.Prompting.Providers;
using Microsoft.Extensions.Time.Testing;

namespace LouisAgent.Cli.Tests.Hosting;

/// <summary>
/// The program a person tries the chat with by hand has a model that does as its last word says, so what they see there
/// is the chat's doing.
/// </summary>
public class KeywordModelTests
{
    /// <summary>One call that asks: a yes pays it, a no reads refused, whatever words came before the last.</summary>
    [TestCase("y", "done: paid 5")]
    [TestCase("n", "refused: you said no")]
    public async Task Pay_AsksOnce(string answer, string result)
    {
        string screen = await PlayAsync("please  PAY ", answer, "exit");

        Assert.That(Results(screen), Is.EqualTo(new[] { result }));
    }

    /// <summary>Two calls that ask, each with its own answer.</summary>
    [Test]
    public async Task Two_AsksAboutEach()
    {
        string screen = await PlayAsync("two", "y", "n", "exit");

        Assert.That(Results(screen), Is.EquivalentTo(new[]
        {
            "done, Pay amount=5: paid 5",
            "refused, Pay amount=7: you said no"
        }));
    }

    /// <summary>
    /// One call longer than a screen is wide, whose last word changes what it means: 300 spaces come before it, and
    /// letters two cells wide.
    /// </summary>
    [Test]
    public async Task Long_AsksAboutACallThatDoesntFit()
    {
        string screen = await PlayAsync("long", "y", "exit");

        string question = screen.Split("? [y] yes")[0].Split("? Run ")[1];
        Assert.Multiple(() =>
        {
            Assert.That(question, Does.StartWith("Pay amount=5, note=\"").And.EndsWith("TWICE\""));
            Assert.That(question, Does.Contain(new string(' ', 300)).And.Contain("日本語").And.Contain("👍"));
            Assert.That(Results(screen), Has.Length.EqualTo(1).And.All.StartsWith("done: paid 5"));
        });
    }

    /// <summary>
    /// A reply that thinks, calls, thinks again and answers, so the rich screen's names for them can be seen.
    /// </summary>
    [Test]
    public async Task Think_ThinksBeforeTheCallAndAfterIt()
    {
        var terminal = new FakeTerminal(200);
        var screen = new RichScreen(new RichConsole(terminal, 200));

        await PlayAsync(screen, "think", "y", "exit");

        string[] shown = ["Thinking", "Answer", "    done: paid 5"];
        Assert.That(terminal.ReadRows().Where(shown.Contains),
            Is.EqualTo(new[] { "Thinking", "    done: paid 5", "Thinking", "Answer" }));
    }

    /// <summary>
    /// A reply that logs in the middle of a row, logs a message of several rows, and goes on logging for as long as its
    /// question waits, so where the colour chat puts a log line can be seen.
    /// </summary>
    [Test]
    [NonParallelizable]
    public async Task Log_LogsWhileItAnswers_AndWhileTheQuestionWaits()
    {
        var clock = new FakeTimeProvider();
        using var opened = new LoggedScreen(200);
        string[] atTheQuestion = [];
        var input = new TimedReader(["log", "y", "exit"], line =>
        {
            if (line != 2) return;
            LoggedScreen.OnAnotherThread(() => clock.Advance(KeywordLog.Between * 3));
            atTheQuestion = [.. opened.Terminal.ReadRows()];
            // Their Enter, which a terminal shows.
            opened.Terminal.Echo('\n');
        });

        await new ConsoleChat(Engine(new KeywordModel("keyword", clock)), opened.Screen, input).RunAsync();
        clock.Advance(KeywordLog.Between * 3);

        const string waiting = "[INFO] The question still waits";
        string[] rows = [.. opened.Terminal.ReadRows()];
        int midAnswer = Array.IndexOf(rows, "[INFO] Logged in the middle of a row");
        Assert.Multiple(() =>
        {
            Assert.That(midAnswer, Is.Positive);
            Assert.That(rows[midAnswer - 1], Is.EqualTo("This row was cut in two, and a line was logged in between."));
            Assert.That(rows, Does.Contain("[WARN] A message of three rows, and the second looks like a result")
                .And.Contain("          done: paid 5").And.Contain("      This is the third"));
            Assert.That(atTheQuestion, Does.Not.Contain(waiting));
            Assert.That(rows.Count(row => row == waiting), Is.EqualTo(3), "and it stops with the question");
        });
    }

    /// <summary>The words that say how to use it name every word it answers to.</summary>
    [Test]
    public void HowToUse_NamesEveryWord([Values("pay", "two", "long", "think", "log")] string word) =>
        Assert.That(KeywordModel.HowToUse.Split(' ', ',', '\n'), Does.Contain(word));

    /// <summary>
    /// Any other word gets a plain reply, after a payment too, so nothing is called that the last word didn't ask for.
    /// </summary>
    [Test]
    public async Task AnyOtherWord_GetsAPlainReply()
    {
        string screen = await PlayAsync("pay", "y", "pay me a visit", "exit");

        string lastTurn = $"Assistant: {KeywordModel.HowToUse}\n\nYou:";
        Assert.Multiple(() =>
        {
            Assert.That(Results(screen), Has.Length.EqualTo(1), "the one payment");
            Assert.That(screen.ReplaceLineEndings("\n").TrimEnd(), Does.EndWith(lastTurn));
        });
    }

    /// <summary>Plays a chat on the program's own model and tools, and gives everything it wrote.</summary>
    private static async Task<string> PlayAsync(params string[] typed)
    {
        var output = new StringWriter();
        await PlayAsync(new PlainScreen(output), typed);
        return output.ToString();
    }

    /// <summary>Plays the same chat on this screen.</summary>
    private static async Task PlayAsync(IChatScreen screen, params string[] typed)
    {
        string lines = string.Concat(typed.Select(line => $"{line}\n"));

        await new ConsoleChat(Engine(new KeywordModel("keyword")), screen, new StringReader(lines)).RunAsync();
    }

    /// <summary>An engine on the program's model and its tool, which asks before anything destructive.</summary>
    private static AgentEngine Engine(KeywordModel model) =>
        AgentEngine.CreateBuilder(new CompositeSkillProvider(), model, TestPaths.Agent(), new EngineLimits())
            .WithToolsets([new BenchTools()]).WithApprovals(AskBeforeDestructive.Instance)
            .WithAudit(InMemoryAuditSink.Shared).Build();

    /// <summary>The result lines, without their indent; no other line of the chat starts four spaces in.</summary>
    private static string[] Results(string screen) =>
    [
        .. screen.ReplaceLineEndings("\n").Split('\n')
            .Where(line => line.StartsWith("    ", StringComparison.Ordinal)).Select(line => line.Trim())
    ];

    /// <summary>Hands out the lines, and has something happen while each is waited for.</summary>
    private sealed class TimedReader(string[] lines, Action<int> waiting) : TextReader
    {
        /// <summary>How many lines were asked for.</summary>
        private int _reads;

        /// <inheritdoc/>
        public override string? ReadLine()
        {
            waiting(++_reads);
            return _reads <= lines.Length ? lines[_reads - 1] : null;
        }
    }
}
