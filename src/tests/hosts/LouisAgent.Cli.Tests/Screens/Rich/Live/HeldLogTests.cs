using LouisAgent.Cli.Screens.Rich.Live;

namespace LouisAgent.Cli.Tests.Screens.Rich.Live;

/// <summary>
/// A log that waits has an end to it, and what found no room is counted and said, so nobody takes a cut log for a whole
/// one.
/// </summary>
public class HeldLogTests
{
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
        const int size = 1_000, most = HeldLog.MostCharacters / size;
        string[] messages = [.. Enumerable.Range(0, most + 1204).Select(at => $"{at} ".PadRight(size, '.'))];
        var log = new HeldLog();

        foreach (string message in messages) log.Add(message);
        var held = log.TakeAll();
        log.Add("the next one");

        Assert.Multiple(() =>
        {
            Assert.That(held[0], Is.EqualTo(leftOut));
            Assert.That(held.Skip(1), Is.EqualTo(messages.Skip(1204)), "the newest, in order");
            Assert.That(log.TakeAll(), Is.EqualTo(new[] { "the next one" }), "handed over and counted once");
        });
    }

    /// <summary>As many characters as there is room for wait whole, and nothing is said to be missing.</summary>
    [Test]
    public void WhatJustFits_IsWhole()
    {
        string[] messages = [new('a', HeldLog.MostCharacters - 1), "b"];
        var log = new HeldLog();

        foreach (string message in messages) log.Add(message);

        Assert.That(log.TakeAll(), Is.EqualTo(messages));
    }

    /// <summary>
    /// One message longer than all the room there is keeps its start, which says what went wrong, and shows that it was
    /// cut.
    /// </summary>
    [Test]
    public void OneMessageLongerThanTheCap_KeepsItsStart()
    {
        string message = $"[ERROR] The camera is gone{new string('.', HeldLog.MostCharacters)}";
        var log = new HeldLog();

        log.Add(message);
        var held = log.TakeAll();

        Assert.That(held, Has.Count.EqualTo(1));
        Assert.Multiple(() =>
        {
            Assert.That(held[0], Has.Length.EqualTo(HeldLog.MostCharacters));
            Assert.That(held[0], Does.EndWith("…"));
            Assert.That(message, Does.StartWith(held[0][..^1]));
        });
    }
}
