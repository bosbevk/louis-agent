using LouisAgent.Cli.Screens.Plain;

namespace LouisAgent.Cli.Tests.Screens;

/// <summary>The plain screen's grey doesn't outlast the text it was for.</summary>
public class GreyTextTests
{
    /// <summary>A write that fails still leaves the terminal in the colour it had.</summary>
    [Test]
    public void GreyIsPutBack_WhenAWriteThrows()
    {
        var colour = ConsoleColor.White;
        var grey = new GreyText(() => colour, painted => colour = painted);
        var screen = new PlainScreen(new BrokenWriter(), grey);

        Assert.Multiple(() =>
        {
            Assert.That(() => screen.ShowThinking("Hm"), Throws.TypeOf<IOException>());
            Assert.That(colour, Is.EqualTo(ConsoleColor.White));
        });
    }

    /// <summary>A screen that can't be written to, such as a closed pipe.</summary>
    private sealed class BrokenWriter : StringWriter
    {
        /// <summary>Fails.</summary>
        public override void Write(string? value) => throw new IOException("closed");
    }
}
