using LouisAgent.Cli.Messages.Holes;
using LouisAgent.Cli.Tests.Terminal;
using LouisAgent.Cli.Tests.Terminal.Keys;

namespace LouisAgent.Cli.Tests.Screens.Rich.LastRow;

/// <summary>
/// A person can make the window wider or narrower while they type, and nothing the chat wrote above that goes away.
/// </summary>
[NonParallelizable]
public class ResizedWindowTests
{
    /// <summary>What the line they answer on starts with.</summary>
    private const string Answers = "  Pay?";

    /// <summary>
    /// The words that ask were broken by the terminal, which can put them together again before the first key. The box
    /// with the call above them stays whole, and what is typed stands behind them.
    /// </summary>
    [TestCase(30, 100, TestName = "Resized: two rows of the answer line become one")]
    [TestCase(20, 100, TestName = "Resized: three rows of the answer line become one")]
    [TestCase(20, 30, TestName = "Resized: three rows of the answer line become two")]
    [TestCase(100, 30, TestName = "Resized: one row of the answer line becomes two")]
    public async Task AtAQuestion_TheBoxStaysWhole(int before, int after)
    {
        using var keys = new FakeKeys();
        using var opened = new LoggedScreen(before, keys: keys);
        opened.Screen.ShowQuestion(new AskToRunHoles("Pay", "amount=5"), isAskedEachTime: false);
        string[] box = [.. opened.Terminal.ReadRows().TakeWhile(row => !row.StartsWith(Answers))];
        var reading = Task.Run(opened.Lines!.ReadLine).WaitAsync(FakeKeys.Patience);
        keys.WaitUntilAsked();

        opened.Resize(after);
        keys.Press("y");
        keys.WaitUntilAsked();
        string[] rows = [.. opened.Terminal.ReadRows()];
        keys.Press("\r");

        Assert.Multiple(() =>
        {
            Assert.That(box, Has.Length.GreaterThan(3), "the box");
            Assert.That(rows.Take(box.Length), Is.EqualTo(box));
            Assert.That(string.Concat(rows.Skip(box.Length)), Does.EndWith("[n] no: y"));
        });
        Assert.That(await reading, Is.EqualTo("y"));
    }
}
