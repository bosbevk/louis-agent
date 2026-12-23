using LouisAgent.Cli.Screens;
using LouisAgent.Cli.Screens.Plain;
using LouisAgent.Cli.Screens.Rich;

namespace LouisAgent.Cli.Tests.Screens;

/// <summary>
/// The rich chat opens only where someone sits at a terminal with colour and wants it. Everywhere else, a file or a
/// script above all, the text stays plain.
/// </summary>
[NonParallelizable]
public class ScreenChoiceTests
{
    /// <summary>A chat in a terminal that shows colour.</summary>
    private static readonly TerminalFacts Rich = new()
    {
        IsChat = true,
        IsInputTerminal = true,
        IsOutputTerminal = true,
        ShowsColour = true,
        IsColourRefused = false
    };

    /// <summary>The table: a chat that fits, and each way it doesn't.</summary>
    private static readonly Dictionary<string, TerminalFacts> Terminals = new()
    {
        ["a chat in a terminal with colour"] = Rich,
        ["a single prompt"] = Rich with { IsChat = false },
        ["input from a file"] = Rich with { IsInputTerminal = false },
        ["output to a file"] = Rich with { IsOutputTerminal = false },
        ["a terminal without colour"] = Rich with { ShowsColour = false },
        ["NO_COLOR"] = Rich with { IsColourRefused = true }
    };

    /// <summary>One thing that isn't so is enough for the plain screen.</summary>
    [TestCase("a chat in a terminal with colour", typeof(RichScreen))]
    [TestCase("a single prompt", typeof(PlainScreen))]
    [TestCase("input from a file", typeof(PlainScreen))]
    [TestCase("output to a file", typeof(PlainScreen))]
    [TestCase("a terminal without colour", typeof(PlainScreen))]
    [TestCase("NO_COLOR", typeof(PlainScreen))]
    public void TheScreen_IsRich_OnlyWhereEverythingFits(string terminal, Type screen)
    {
        var output = Console.Out;
        Console.SetOut(new StringWriter());
        try
        {
            using var opened = ChatScreens.Open(Terminals[terminal]);

            Assert.That(opened, Is.TypeOf(screen));
        }
        finally
        {
            Console.SetOut(output);
        }
    }

    /// <summary>The setting refuses colour whatever it holds, but not when it holds nothing.</summary>
    [TestCase(null, false)]
    [TestCase("", false)]
    [TestCase("1", true)]
    [TestCase("0", true)]
    public void NoColour_IsAskedForByAnyValue(string? value, bool isRefused)
    {
        string? before = Environment.GetEnvironmentVariable("NO_COLOR");
        try
        {
            Environment.SetEnvironmentVariable("NO_COLOR", value);

            Assert.That(TerminalFacts.Read(isChat: true).IsColourRefused, Is.EqualTo(isRefused));
        }
        finally
        {
            Environment.SetEnvironmentVariable("NO_COLOR", before);
        }
    }
}
