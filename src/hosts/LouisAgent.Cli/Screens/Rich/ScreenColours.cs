using Spectre.Console;

namespace LouisAgent.Cli.Screens.Rich;

/// <summary>
/// What each colour on the rich screen means. They are among the sixteen every terminal has a shade of its own for, so
/// the person's theme decides how they look.
/// </summary>
internal static class ScreenColours
{
    /// <summary>The colour the terminal writes in by itself.</summary>
    public static Style Plain { get; } = Style.Plain;

    /// <summary>What stands behind the answer: the thinking, the tool lines, the cost.</summary>
    public static Style Quiet { get; } = new(Color.Grey);

    /// <summary>The chat's own colour, for what is neither good nor bad.</summary>
    public static Style Accent { get; } = new(Color.Teal);

    /// <summary>It works.</summary>
    public static Style Good { get; } = new(Color.Green);

    /// <summary>Look at it before you go on.</summary>
    public static Style Warning { get; } = new(Color.Olive);

    /// <summary>It doesn't work.</summary>
    public static Style Bad { get; } = new(Color.Maroon);

    /// <summary>The colour of an outcome's word. A tool that failed politely is done too, so it isn't green.</summary>
    public static Style For(ToolOutcome outcome) => outcome switch
    {
        ToolOutcome.Done => Accent,
        ToolOutcome.Failed => Bad,
        ToolOutcome.Refused or ToolOutcome.NotRun or ToolOutcome.MayHaveRun => Warning,
        _ => throw new ArgumentOutOfRangeException(nameof(outcome), outcome, null)
    };

    /// <summary>The colour of what the chat itself has to say.</summary>
    public static Style For(ChatNotice kind) => kind switch
    {
        ChatNotice.CommandReply => Plain,
        ChatNotice.Stopped => Warning,
        ChatNotice.Failed => Bad,
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, null)
    };
}
