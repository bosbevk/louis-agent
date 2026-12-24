using LouisAgent.Cli.Screens.Rich.Typing;

namespace LouisAgent.Cli.Tests.Screens.Rich.Typing;

/// <summary>What a person sent in this chat is there to bring back, the last one first.</summary>
public class LineHistoryTests
{
    /// <summary>One step back is the last message, and past the oldest there is nothing.</summary>
    [TestCase(1, "three")]
    [TestCase(2, "two")]
    [TestCase(3, "one")]
    [TestCase(4, null)]
    [TestCase(0, null)]
    public void StepsBack_CountFromTheLastMessage(int stepsBack, string? message)
    {
        var history = Keep("one", "two", "three");

        Assert.Multiple(() =>
        {
            Assert.That(history.Find(1), Is.EqualTo("three"));
            Assert.That(history.Find(stepsBack), Is.EqualTo(message));
        });
    }

    /// <summary>A message with nothing to read in it isn't sent, so it isn't brought back either.</summary>
    [Test]
    public void ABlankMessage_IsNotKept()
    {
        var history = Keep("one", "", "   ");

        Assert.Multiple(() =>
        {
            Assert.That(history.Find(1), Is.EqualTo("one"));
            Assert.That(history.Find(2), Is.Null);
        });
    }

    /// <summary>The same message twice in a row is one step, and sent again later it is a step of its own.</summary>
    [Test]
    public void TheSameMessageTwiceInARow_IsOneStep()
    {
        var history = Keep("go on", "go on", "stop", "go on");

        Assert.That(new[] { history.Find(1), history.Find(2), history.Find(3), history.Find(4) },
            Is.EqualTo(new[] { "go on", "stop", "go on", null }));
    }

    /// <summary>A history of these messages, sent in this order.</summary>
    private static LineHistory Keep(params string[] messages)
    {
        var history = new LineHistory();
        foreach (string message in messages) history.Keep(message);
        return history;
    }
}
