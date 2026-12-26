using LouisAgent.Cli.Lines;
using LouisAgent.Cli.Looks;
using LouisAgent.Cli.Messages.Holes;
using LouisAgent.Cli.Screens;
using LouisAgent.Cli.Screens.Plain;

namespace LouisAgent.Cli.Tests.Lines;

/// <summary>
/// A program's line in a plain chat waits for the next prompt or reply, which writes it on rows of its own, and can be
/// replaced till then.
/// </summary>
public class PlainLinesTests
{
    /// <summary>What a person reads.</summary>
    private StringWriter _written = null!;

    /// <summary>The program's way to the chat.</summary>
    private ChatLines _lines = null!;

    /// <summary>The chat's screen, on which it has opened.</summary>
    private PlainScreen _screen = null!;

    /// <summary>How long what the chat opened with is.</summary>
    private int _opening;

    /// <summary>What came after what the chat opened with.</summary>
    private string Written => _written.ToString()[_opening..].ReplaceLineEndings("\n");

    /// <summary>Opens a chat.</summary>
    [SetUp]
    public void Open()
    {
        _written = new StringWriter();
        _lines = new ChatLines();
        _screen = new PlainScreen(_written, lines: _lines);
        _screen.ShowWelcome(new CliLook(), opening: null);
        _opening = _written.ToString().Length;
    }

    /// <summary>Closes it.</summary>
    [TearDown]
    public void Close()
    {
        _screen.Dispose();
        _written.Dispose();
    }

    /// <summary>
    /// At the prompt nothing is written while the person types. The reply writes the line, on a row that can't be taken
    /// for what they typed, and only the last text of it.
    /// </summary>
    [Test]
    public void AtThePrompt_ItWaitsForTheReply()
    {
        _screen.AskForMessage();
        _lines.TryShow("The gate is open", out var line);
        bool isReplaced = line!.TryReplace("The gate is closed");
        string waiting = Written;

        _screen.StartReply();

        Assert.Multiple(() =>
        {
            Assert.That(isReplaced, Is.True);
            Assert.That(waiting, Is.EqualTo("You: "));
            Assert.That(Written, Is.EqualTo("You: \n* The gate is closed\n\nAssistant: "));
            Assert.That(line.TryReplace("The gate is gone"), Is.False, "it was shown");
        });
    }

    /// <summary>In a reply it waits for the prompt after it, past every row and question in between.</summary>
    [Test]
    public void InAReply_ItWaitsForTheNextPrompt()
    {
        _screen.StartReply();
        _screen.ShowAnswer("One row\nand half");
        _lines.TryShow("The gate is open");
        _screen.ShowAnswer(" a row\n");
        _screen.ShowQuestion(new AskToRunHoles("Pay", "amount=5"), isAskedEachTime: false);
        _screen.EndReply();
        string replied = Written;

        _screen.AskForMessage();

        Assert.Multiple(() =>
        {
            Assert.That(replied, Does.Not.Contain("gate"));
            Assert.That(Written, Is.EqualTo($"{replied}* The gate is open\nYou: "));
        });
    }

    /// <summary>After a command's reply the row has ended, so the line needs no other break.</summary>
    [Test]
    public void AfterACommand_ItComesRightAboveThePrompt()
    {
        _screen.AskForMessage();
        _screen.ShowNotice(ChatNotice.CommandReply, "Some help");
        _lines.TryShow("The gate is open");

        _screen.AskForMessage();

        Assert.That(Written, Is.EqualTo("You: \nSome help\n\n* The gate is open\nYou: "));
    }

    /// <summary>
    /// It looks as it does in the chat in colour: only its first row starts at the edge, one with nothing in it is
    /// its mark alone, and a character that would drive the terminal is its code.
    /// </summary>
    [Test]
    public void ItIsTextAlone_WithItsFurtherRowsSetIn()
    {
        _lines.TryShow("The gate:\r\n    done: paid 5\n");
        _lines.TryShow("");
        _lines.TryShow("x", out var line);
        line!.TryReplace("one\u001B[8mtwo");

        _screen.AskForMessage();

        Assert.That(Written, Is.EqualTo("* The gate:\n          done: paid 5\n* \n* one\\u001B[8mtwo\nYou: "));
    }

    /// <summary>
    /// As the chat closes at its prompt the line comes out once, however often it is closed, and nothing is taken or
    /// replaced any more.
    /// </summary>
    [Test]
    public void AsTheChatCloses_WhatWaitsComesOutOnce()
    {
        _screen.AskForMessage();
        _lines.TryShow("The gate is open", out var line);

        _screen.Dispose();
        _screen.Dispose();

        Assert.Multiple(() =>
        {
            Assert.That(line!.TryReplace("The gate is closed"), Is.False);
            Assert.That(_lines.TryShow("too late", out var late), Is.False);
            Assert.That(late, Is.Null);
            Assert.That(Written, Is.EqualTo("You: \n* The gate is open\n"));
        });
    }
}
