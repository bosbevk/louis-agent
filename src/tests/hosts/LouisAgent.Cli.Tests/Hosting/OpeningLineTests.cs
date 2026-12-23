using LouisAgent.Abstractions.Messages;
using LouisAgent.Choices;
using LouisAgent.Cli.Messages;

namespace LouisAgent.Cli.Tests.Hosting;

/// <summary>
/// What the program has to say before the first question is the last thing on the screen when the person is asked for
/// it, and never in the way of a script that reads the answer.
/// </summary>
[NonParallelizable]
public class OpeningLineTests
{
    /// <summary>What the program says.</summary>
    private const string Opening = "Pretend on this Eye: camera.";

    /// <summary>The toolset these programs name.</summary>
    private static readonly string Web = TestToolset.Web.Wire();

    /// <summary>The prompt the person types at.</summary>
    private static readonly string Prompt = MessageText.Format(CliUserText.YouPrompt);

    /// <summary>
    /// The opening comes after the start's log and the banner, with nothing between it and the first prompt, and is
    /// said once, however long the chat goes on.
    /// </summary>
    [Test]
    public async Task TheOpening_IsTheLastThingBeforeTheFirstPrompt_AndSaidOnce()
    {
        var program = new TerminalProgram("hello", "hello again", "exit");

        await program.RunAsync(host => host.RunCliAsync([], [Web], Opening));

        string beforeTheFirstPrompt = program.Screen.Split(Prompt)[0];
        Assert.Multiple(() =>
        {
            Assert.That(beforeTheFirstPrompt, Does.Contain("Toolsets web:"), "the start's log is on the screen");
            Assert.That(beforeTheFirstPrompt, Does.Contain(MessageText.Format(CliUserText.BannerCommands)));
            Assert.That(beforeTheFirstPrompt.TrimEnd(), Does.EndWith(Opening));
            Assert.That(program.Screen.Split(Opening), Has.Length.EqualTo(2), "said once");
        });
    }

    /// <summary>
    /// For a single question the opening goes to stderr, after the start's log and before the answer, so stdout holds
    /// only the reply: here the answer, since this model neither thinks nor calls a tool.
    /// </summary>
    [Test]
    public async Task ForASingleQuestion_TheOpeningIsOnStderr_NeverOnStdout()
    {
        var program = new TerminalProgram();

        await program.RunAsync(host => host.RunCliAsync(["hello"], [Web], Opening));

        Assert.Multiple(() =>
        {
            Assert.That(program.Output.Trim(), Is.EqualTo(TerminalProgram.Answer));
            Assert.That(program.Errors.Split(Opening), Has.Length.EqualTo(2), "said once");
            Assert.That(program.Screen.Split(Opening)[0], Does.Contain("Toolsets web:"));
            Assert.That(program.Screen.Split(Opening)[0], Does.Not.Contain(TerminalProgram.Answer));
        });
    }

    /// <summary>With no opening, or a blank one, the banner is followed by the prompt as it always was.</summary>
    [TestCase(null)]
    [TestCase("")]
    [TestCase(" \n")]
    public async Task WithNoOpening_NothingIsAdded(string? opening)
    {
        var program = new TerminalProgram("exit");

        await program.RunAsync(host => host.RunCliAsync([], [Web], opening));

        Assert.That(program.Output, Is.EqualTo(BannerAnd(Prompt)));
    }

    /// <summary>A program that names nothing has the same screen as ever.</summary>
    [Test]
    public async Task WithNothingNamed_TheScreenIsAsItWas()
    {
        var program = new TerminalProgram("exit");

        await program.RunAsync(host => host.RunCliAsync([]));

        Assert.That(program.Output, Is.EqualTo(BannerAnd(Prompt)));
    }

    /// <summary>
    /// With no opening a single question leaves stderr to the log, whose lines each start with their level.
    /// </summary>
    [Test]
    public async Task ForASingleQuestion_WithNoOpening_StderrIsTheLogAlone()
    {
        var program = new TerminalProgram();

        await program.RunAsync(host => host.RunCliAsync(["hello"], [Web]));

        Assert.Multiple(() =>
        {
            Assert.That(program.Output.Trim(), Is.EqualTo(TerminalProgram.Answer));
            Assert.That(program.Errors.TrimEnd().Split('\n'), Is.All.StartsWith("["));
        });
    }

    /// <summary>
    /// The opening's own lines stay lines, however they end, and a character that doesn't show is written as its
    /// code: a value the program read from elsewhere can't clear the screen or write over a line.
    /// </summary>
    [Test]
    public async Task AnOpeningOfSeveralLines_KeepsThem_AndShowsWhatIsHidden()
    {
        var program = new TerminalProgram("exit");

        await program.RunAsync(host =>
            host.RunCliAsync([], [Web], "Not ok: \"head\"\u001B[2J.\nPretend:\r\n camera\rspeaker \u202E."));

        string[] shown = ["Not ok: \"head\"\\u001B[2J.", "Pretend:", " camera\\rspeaker \\u202E.", "", ""];
        Assert.That(program.Output, Is.EqualTo(BannerAnd($"{string.Join(Environment.NewLine, shown)}{Prompt}")));
    }

    /// <summary>The banner, and what comes after it.</summary>
    private static string BannerAnd(string rest)
    {
        CliUserText[] banner = [CliUserText.Banner, CliUserText.BannerHelp, CliUserText.BannerCommands];
        return $"{string.Concat(banner.Select(line => $"{MessageText.Format(line)}{Environment.NewLine}"))}{rest}";
    }
}
