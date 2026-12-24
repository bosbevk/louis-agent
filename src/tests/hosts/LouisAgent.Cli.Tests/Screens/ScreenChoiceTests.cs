using LouisAgent.Cli.Screens;
using LouisAgent.Cli.Screens.Plain;
using LouisAgent.Cli.Screens.Rich;
using LouisAgent.Cli.Screens.Rich.Output;
using LouisAgent.Cli.Tests.Terminal;

namespace LouisAgent.Cli.Tests.Screens;

/// <summary>
/// The rich chat opens only where someone sits at a terminal with colour and wants it. Everywhere else, a file or a
/// script above all, the text stays plain.
/// </summary>
[NonParallelizable]
public class ScreenChoiceTests
{
    /// <summary>The table: a chat that fits, and each way it doesn't.</summary>
    private static readonly Dictionary<string, TerminalFacts> Table = new()
    {
        ["a chat in a terminal with colour"] = Terminals.Rich,
        ["a single prompt"] = Terminals.Rich with { IsChat = false },
        ["input from a file"] = Terminals.Rich with { IsInputTerminal = false },
        ["output to a file"] = Terminals.Rich with { IsOutputTerminal = false },
        ["a terminal without colour"] = Terminals.Rich with { ShowsColour = false },
        ["NO_COLOR"] = Terminals.Rich with { IsColourRefused = true },
        ["nothing known"] = new TerminalFacts()
    };

    /// <summary>One thing that isn't so is enough for the plain screen.</summary>
    [TestCase("a chat in a terminal with colour", typeof(RichScreen))]
    [TestCase("a single prompt", typeof(PlainScreen))]
    [TestCase("input from a file", typeof(PlainScreen))]
    [TestCase("output to a file", typeof(PlainScreen))]
    [TestCase("a terminal without colour", typeof(PlainScreen))]
    [TestCase("NO_COLOR", typeof(PlainScreen))]
    [TestCase("nothing known", typeof(PlainScreen))]
    public void TheScreen_IsRich_OnlyWhereEverythingFits(string terminal, Type screen)
    {
        var output = Console.Out;
        Console.SetOut(new StringWriter());
        try
        {
            using var opened = ChatScreens.Open(Table[terminal]);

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
    public void NoColour_IsAskedForByAnyValue(string? value, bool isRefused) =>
        InATerminal([("NO_COLOR", value)], () =>
            Assert.That(TerminalFacts.Read(isChat: true).IsColourRefused, Is.EqualTo(isRefused)));

    /// <summary>
    /// A Windows console shows 24-bit colour whenever it shows any. Anywhere else a terminal says so itself, in a
    /// setting of its own, and one that doesn't has sixteen.
    /// </summary>
    [TestCase("truecolor", true)]
    [TestCase("24bit", true)]
    [TestCase("256color", false)]
    [TestCase(null, false)]
    public void TrueColour_IsWhatTheTerminalSaysOfItself(string? said, bool isTrue) =>
        InATerminal([("NO_COLOR", null), ("TERM", "xterm-256color"), ("COLORTERM", said)], () =>
            Assert.That(TerminalOutput.FindsTrueColour(new StringWriter()),
                Is.EqualTo(isTrue || OperatingSystem.IsWindows())));

    /// <summary>A terminal that shows no colour at all shows none of 24 bits either.</summary>
    [Test]
    public void WhereNoColourShows_NoTrueColourDoes() =>
        InATerminal([("NO_COLOR", "1"), ("TERM", "xterm-256color"), ("COLORTERM", "truecolor")], () =>
            Assert.That(TerminalOutput.FindsTrueColour(new StringWriter()), Is.False));

    /// <summary>Does this where the terminal's settings are these, and puts back the ones there were.</summary>
    private static void InATerminal((string Name, string? Value)[] settings, Action check)
    {
        var before = settings.Select(setting => (setting.Name, Environment.GetEnvironmentVariable(setting.Name)))
            .ToArray();
        try
        {
            foreach (var (name, value) in settings) Environment.SetEnvironmentVariable(name, value);

            check();
        }
        finally
        {
            foreach (var (name, value) in before) Environment.SetEnvironmentVariable(name, value);
        }
    }
}
