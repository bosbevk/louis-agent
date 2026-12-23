using LouisAgent.Abstractions.Messages;
using LouisAgent.Cli.Messages;
using LouisAgent.Cli.Messages.Holes.Screen;
using LouisAgent.Cli.Text;

namespace LouisAgent.Cli.Looks;

/// <summary>
/// The words a chat opens with, the same on every screen: whose chat it is, what for, and what it runs on. Nothing in
/// them is hidden, so a screen can draw them as they are.
/// </summary>
/// <param name="Title">The program's name, with its version when it gave one; louis-agent when it gave no name.</param>
internal sealed record WelcomeWords(string Title)
{
    /// <summary>The program's web address; none when it gave none.</summary>
    public string? Address { get; init; }

    /// <summary>What the program is for; none when it didn't say.</summary>
    public string? Purpose { get; init; }

    /// <summary>That it runs on louis-agent, and which version; none when the chat is louis-agent's own.</summary>
    public string? RunsOn { get; init; }

    /// <summary>Where louis-agent lives on the web, which goes with <see cref="RunsOn"/>.</summary>
    public string FrameworkAddress { get; } = MessageText.Format(CliUserText.FrameworkAddress);

    /// <summary>The words for this look, on the version of louis-agent the chat runs on.</summary>
    public static WelcomeWords Of(CliLook look) => Of(look, FrameworkVersion.Read());

    /// <summary>The words for this look, on this version of louis-agent.</summary>
    public static WelcomeWords Of(CliLook look, string frameworkVersion)
    {
        string framework = MessageText.Format(CliUserText.FrameworkName);
        string? name = ShowOrNull(look.Name);
        // Without a name the chat is louis-agent's own: it doesn't run on itself, and the version given isn't its.
        string? runsOn = name is null ? null : FormatRunsOn(AddVersion(framework, ShowOrNull(frameworkVersion)));
        return new WelcomeWords(name is null ? framework : AddVersion(name, ShowOrNull(look.Version)))
        {
            Address = ShowOrNull(look.Address),
            Purpose = ShowOrNull(look.Purpose),
            RunsOn = runsOn
        };
    }

    /// <summary>The words one under another, for a screen that draws nothing.</summary>
    public IEnumerable<string> ListUnderTitle() =>
        new[] { Address, Purpose, RunsOn, RunsOn is null ? null : FrameworkAddress }.OfType<string>();

    /// <summary>That a program runs on this framework.</summary>
    private static string FormatRunsOn(string framework)
    {
        var built = new RunsOnHoles(framework);
        return MessageText.Format(CliUserText.RunsOn, built);
    }

    /// <summary>The name and the version it is at, or the name alone.</summary>
    private static string AddVersion(string name, string? version)
    {
        if (version is null) return name;
        var both = new NameAndVersionHoles(name, version);
        return MessageText.Format(CliUserText.NameAndVersion, both);
    }

    /// <summary>The text with nothing in it hidden, or none when it is blank.</summary>
    private static string? ShowOrNull(string? text) =>
        string.IsNullOrWhiteSpace(text) ? null : VisibleText.Escape(text);
}
