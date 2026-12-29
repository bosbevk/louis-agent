using LouisAgent.Cli.Lines;
using LouisAgent.Cli.Screens;
using LouisAgent.Cli.Tests.Hosting;
using LouisAgent.Cli.Tests.Terminal;
using LouisAgent.Cli.Tests.Terminal.Keys;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;

namespace LouisAgent.Cli.Tests.Lines;

/// <summary>
/// A whole program that takes the lines from its host's services: they show in its chat on either screen, and nowhere
/// before it opens, after it has closed or at a single prompt.
/// </summary>
[NonParallelizable]
public class ProgramLinesTests
{
    /// <summary>What the program shows while the model answers.</summary>
    private const string Line = "The gate is open";

    /// <summary>What it tries to show before the chat.</summary>
    private const string TooEarly = "too early";

    /// <summary>What it tries to show after it.</summary>
    private const string TooLate = "too late";

    /// <summary>What it tries to keep at the bottom.</summary>
    private const string Total = "total: 4";

    /// <summary>Whether the program was told yes for its bottom line, while the model answered.</summary>
    private bool _isBottomTaken;

    /// <summary>Whether the program was told yes before the chat, during its reply, and after it.</summary>
    private (bool Before, bool During, bool After) _taken;

    /// <summary>In a chat the line shows, and what came too early or too late doesn't.</summary>
    [Test]
    public async Task InAChat_ItsLineShows([Values] bool isRich)
    {
        string output = await RunAsync([], Terminals.Rich with { IsColourRefused = !isRich });

        Assert.Multiple(() =>
        {
            Assert.That(_taken, Is.EqualTo((false, true, false)));
            Assert.That(output.Split(Line), Has.Length.EqualTo(2), "once");
            Assert.That(output, Does.Not.Contain(TooEarly).And.Not.Contain(TooLate));
        });
    }

    /// <summary>
    /// The plain chat, which output to a file and no colour get, has no place under what is typed, so the program is
    /// told no and nothing of the text is written.
    /// </summary>
    [Test]
    public async Task InAPlainChat_TheresNoBottomLine([Values] bool isToAFile)
    {
        var facts = isToAFile
            ? Terminals.Rich with { IsOutputTerminal = false }
            : Terminals.Rich with { IsColourRefused = true };

        string output = await RunAsync([], facts);

        Assert.Multiple(() =>
        {
            Assert.That(_isBottomTaken, Is.False);
            Assert.That(output, Does.Not.Contain(Total));
        });
    }

    /// <summary>A script may read what a single prompt writes, so the program's lines have no place in it.</summary>
    [Test]
    public async Task AtASinglePrompt_ItSaysNo()
    {
        string output = await RunAsync(["hello"], Terminals.Rich with { IsChat = false });

        Assert.Multiple(() =>
        {
            Assert.That(_taken, Is.EqualTo((false, false, false)));
            Assert.That(output, Does.Contain(TerminalProgram.Answer));
            Assert.That(output, Does.Not.Contain(Line).And.Not.Contain(TooEarly).And.Not.Contain(TooLate));
        });
    }

    /// <summary>
    /// Runs a program that has a line before, during and after its chat, and gives what it wrote to stdout.
    /// </summary>
    private async Task<string> RunAsync(string[] args, TerminalFacts facts)
    {
        using var keys = new FakeKeys();
        ChatLines? lines = null;
        var program = new TerminalProgram("hello", "exit")
        {
            Keys = keys,
            Model = new FakeChatClient(_ =>
            {
                _taken.During = lines!.TryShow(Line);
                _isBottomTaken = lines.TrySetBottomLine(Total);
                return new ChatResponse(new ChatMessage(ChatRole.Assistant, TerminalProgram.Answer));
            })
        };
        keys.Press("hello\rexit\r");

        await program.RunAsync(async host =>
        {
            lines = host.Services.GetRequiredService<ChatLines>();
            _taken.Before = lines.TryShow(TooEarly);
            var running = Task.Run(() => CliHost.RunCliAsync(host, args, [], opening: null, look: null, facts));
            await running.WaitAsync(FakeKeys.Patience);
            _taken.After = lines.TryShow(TooLate);
        });
        return program.Output;
    }
}
