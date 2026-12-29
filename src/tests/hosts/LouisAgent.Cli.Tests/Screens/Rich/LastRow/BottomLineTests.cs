using LouisAgent.Cli.Screens.Rich;
using LouisAgent.Cli.Screens.Rich.LastRow;
using LouisAgent.Cli.Tests.Terminal;

namespace LouisAgent.Cli.Tests.Screens.Rich.LastRow;

/// <summary>
/// The one line a program keeps at the bottom stands under whatever stands there, and goes where that goes. A bar in
/// the rows shows the cursor.
/// </summary>
[NonParallelizable]
public class BottomLineTests
{
    /// <summary>What stands before a message.</summary>
    private const string You = "You: ";

    /// <summary>What a program keeps at the bottom.</summary>
    private const string Total = "total: 4";

    /// <summary>
    /// Under a line of several rows with the cursor in the middle of them it stands last, the cursor stays where it was,
    /// and Enter takes it away.
    /// </summary>
    [Test]
    public void ABottomLine_StaysUnderWhatIsTyped()
    {
        using var opened = Open(width: 20);
        const string text = "take a photo of the gate and the garden";
        opened.Way.TrySetBottomLine(Total);

        opened.Way.TryShowTyped(Rows(text, text.IndexOf("gate", StringComparison.Ordinal)));
        var first = opened.Terminal.ReadRowsWithCursor();
        opened.Way.TryShowTyped(Rows(text, 0));
        var moved = opened.Terminal.ReadRowsWithCursor();
        opened.Way.Write("\n", ScreenColours.Plain);

        Assert.Multiple(() =>
        {
            Assert.That(first,
                Is.EqualTo(new[] { "You: take a photo o", "f the |gate and the ", "garden", Total }));
            Assert.That(moved,
                Is.EqualTo(new[] { "You: |take a photo o", "f the gate and the ", "garden", Total }));
            Assert.That(opened.Terminal.ReadRows(),
                Is.EqualTo(new[] { "You: take a photo of", " the gate and the ga", "rden", "" }));
        });
    }

    /// <summary>A screen a person types on.</summary>
    private static LoggedScreen Open(int width = 80, int height = 24) => new(width, isTypedOn: true, height: height);

    /// <summary>The line for a message with this text and the cursor there.</summary>
    private static TypedRows Rows(string text, int cursor) => new(You, ScreenColours.Accent, text, cursor);
}
