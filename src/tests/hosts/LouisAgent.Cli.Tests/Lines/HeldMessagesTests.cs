using LouisAgent.Cli.Lines;
using LouisAgent.Cli.Screens.Plain;

namespace LouisAgent.Cli.Tests.Lines;

/// <summary>
/// What waits has an end to it, for the log and for the program's lines apart, and what found no room is counted and
/// said, so nobody takes a cut log for a whole one.
/// </summary>
public class HeldMessagesTests
{
    /// <summary>How long each message of a flood is.</summary>
    private const int Size = 1_000;

    /// <summary>
    /// When there is no room the oldest go, each whole, and the first thing handed over says how many. That is said
    /// once: what comes after is a log of its own.
    /// </summary>
    [Test]
    public void MoreThanFits_LeavesOutTheOldest_AndSaysHowMany()
    {
        const string leftOut = """
                               Older log messages left out: 1204. An error may be among them. With Agent:LogDirectory set, the run's log file has them.
                               """;
        string[] messages = Flood(HeldMessages.MostLogCharacters / Size + 1204);
        var held = new HeldMessages();

        foreach (string message in messages) held.AddLog(message);
        string[] all = TakeAll(held);
        held.AddLog("the next one");

        Assert.Multiple(() =>
        {
            Assert.That(all[0], Is.EqualTo(leftOut));
            Assert.That(all.Skip(1), Is.EqualTo(messages.Skip(1204)), "the newest, in order");
            Assert.That(TakeAll(held), Is.EqualTo(new[] { "the next one" }), "handed over and counted once");
        });
    }

    /// <summary>As many characters as there is room for wait whole, and nothing is said to be missing.</summary>
    [Test]
    public void WhatJustFits_IsWhole()
    {
        string[] messages = [new('a', HeldMessages.MostLogCharacters - 1), "b"];
        var held = new HeldMessages();

        foreach (string message in messages) held.AddLog(message);

        Assert.That(TakeAll(held), Is.EqualTo(messages));
    }

    /// <summary>
    /// One message longer than all the room there is keeps its start, which says what went wrong, and shows that it was
    /// cut.
    /// </summary>
    [Test]
    public void OneMessageLongerThanTheCap_KeepsItsStart()
    {
        string message = $"[ERROR] The camera is gone{new string('.', HeldMessages.MostLogCharacters)}";
        var held = new HeldMessages();

        held.AddLog(message);
        string[] all = TakeAll(held);

        Assert.That(all, Has.Length.EqualTo(1));
        Assert.Multiple(() =>
        {
            Assert.That(all[0], Has.Length.EqualTo(HeldMessages.MostLogCharacters));
            Assert.That(all[0], Does.EndWith("…"));
            Assert.That(message, Does.StartWith(all[0][..^1]));
        });
    }

    /// <summary>
    /// A flood of the program's lines pushes out its own oldest alone. How many is said where they are missing, under
    /// the log message that came before them.
    /// </summary>
    [Test]
    public void AFloodOfLines_LeavesEveryLogMessage()
    {
        string[] lines = Flood(HeldMessages.MostLineCharacters / Size + 5);
        var held = new HeldMessages();

        held.AddLog("[ERROR] before");
        foreach (string line in lines) held.AddLine(NewLine(), line);
        held.AddLog("[ERROR] after");

        string[] expected =
        [
            "[ERROR] before", "Older lines from this program left out: 5.", .. lines[5..], "[ERROR] after"
        ];
        Assert.That(TakeAll(held), Is.EqualTo(expected));
    }

    /// <summary>A flood of the log leaves a line of the program's where it was, and it can still be replaced.</summary>
    [Test]
    public void AFloodOfTheLog_LeavesALine()
    {
        var line = NewLine();
        var held = new HeldMessages();

        held.AddLine(line, "The gate is open");
        foreach (string message in Flood(HeldMessages.MostLogCharacters / Size + 5)) held.AddLog(message);
        bool isReplaced = held.TryReplace(line, "The gate is closed");
        string[] all = TakeAll(held);

        Assert.Multiple(() =>
        {
            Assert.That(isReplaced, Is.True);
            Assert.That(all[0], Does.StartWith("Older log messages left out: 5."));
            Assert.That(all[^1], Is.EqualTo("The gate is closed"));
        });
    }

    /// <summary>
    /// A replaced line comes after what was said since, or it would tell the newest of all before something older.
    /// </summary>
    [Test]
    public void AReplacedLine_ComesAfterWhatCameInBetween()
    {
        var line = NewLine();
        var held = new HeldMessages();

        held.AddLine(line, "The gate is open");
        held.AddLog("[INFO] in between");
        held.TryReplace(line, "The gate is closed");

        Assert.That(TakeAll(held), Is.EqualTo(new[] { "[INFO] in between", "The gate is closed" }));
    }

    /// <summary>One line is replaced and the other stays, whichever of the two came last.</summary>
    [Test]
    public void OfTwoLines_OnlyTheOneIsReplaced([Values] bool isTheNewest)
    {
        ChatLine gate = NewLine(), alarm = NewLine();
        var held = new HeldMessages();

        held.AddLine(gate, "gate");
        held.AddLine(alarm, "alarm");
        held.TryReplace(isTheNewest ? alarm : gate, "new");

        Assert.That(TakeAll(held), Is.EqualTo(new[] { isTheNewest ? "gate" : "alarm", "new" }));
    }

    /// <summary>
    /// A line that found no room was never shown, and can't be replaced all the same. Nothing is kept of the new text.
    /// </summary>
    [Test]
    public void ALineThatWasPushedOut_CantBeReplaced()
    {
        var line = NewLine();
        var held = new HeldMessages();

        held.AddLine(line, "The gate is open");
        foreach (string later in Flood(HeldMessages.MostLineCharacters / Size)) held.AddLine(NewLine(), later);
        bool isReplaced = held.TryReplace(line, "The gate is closed");

        Assert.Multiple(() =>
        {
            Assert.That(isReplaced, Is.False);
            Assert.That(TakeAll(held), Has.None.EqualTo("The gate is closed"));
        });
    }

    /// <summary>A replaced line gives its room back, so one that is replaced for ever pushes nothing out.</summary>
    [Test]
    public void AReplacedLine_TakesItsRoomOnce()
    {
        var line = NewLine();
        var held = new HeldMessages();

        held.AddLine(NewLine(), "alarm");
        held.AddLine(line, "first");
        foreach (string text in Flood(100)) held.TryReplace(line, text);

        Assert.That(TakeAll(held), Is.EqualTo(new[] { "alarm", Flood(100)[^1] }));
    }

    /// <summary>Lines with nothing in them take room too, or there would be no end to them.</summary>
    [Test]
    public void EmptyLines_TakeRoomToo()
    {
        var held = new HeldMessages();

        for (int at = 0; at < HeldMessages.MostLineCharacters + 1; at++) held.AddLine(NewLine(), string.Empty);

        Assert.That(TakeAll(held)[0], Is.EqualTo("Older lines from this program left out: 1."));
    }

    /// <summary>Hands over everything that waits, and gives what each says.</summary>
    private static string[] TakeAll(HeldMessages held) => [.. held.TakeAll().Select(message => message.Text)];

    /// <summary>This many messages, each with its number and all as long.</summary>
    private static string[] Flood(int count) =>
        [.. Enumerable.Range(0, count).Select(at => $"{at} ".PadRight(Size, '.'))];

    /// <summary>A line of the program's.</summary>
    private static ChatLine NewLine() => new(new PlainLines());
}
