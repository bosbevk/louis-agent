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

    /// <summary>Someone who asked for no colour gets the text in the colour their terminal has.</summary>
    [Test]
    public void WithColourRefused_NothingIsPainted()
    {
        List<ConsoleColor> painted = [];
        var output = new StringWriter();
        var grey = new GreyText(() => ConsoleColor.White, painted.Add) { IsColourRefused = true };

        new PlainScreen(output, grey).ShowThinking("Hm");

        Assert.Multiple(() =>
        {
            Assert.That(painted, Is.Empty);
            Assert.That(output.ToString(), Is.EqualTo("Hm"));
        });
    }

    /// <summary>The console's own grey obeys the setting many programs share.</summary>
    [TestCase("1", true)]
    [TestCase(null, false)]
    [NonParallelizable]
    public void TheConsolesGrey_ObeysNoColour(string? noColour, bool isRefused)
    {
        string? before = Environment.GetEnvironmentVariable("NO_COLOR");
        try
        {
            Environment.SetEnvironmentVariable("NO_COLOR", noColour);

            Assert.That(GreyText.OfConsole().IsColourRefused, Is.EqualTo(isRefused));
        }
        finally
        {
            Environment.SetEnvironmentVariable("NO_COLOR", before);
        }
    }

    /// <summary>A screen that can't be written to, such as a closed pipe.</summary>
    private sealed class BrokenWriter : StringWriter
    {
        /// <summary>Fails.</summary>
        public override void Write(string? value) => throw new IOException("closed");
    }
}
