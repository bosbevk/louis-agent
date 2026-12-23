namespace LouisAgent.Cli.Text;

/// <summary>A tool's status as every screen shows it: one line whatever it holds, cut short when it runs long.</summary>
internal static class StatusLine
{
    /// <summary>How long the line may be before it is cut, so one call can't fill the screen.</summary>
    private const int MaxChars = 160;

    /// <summary>The status on its one line.</summary>
    public static string Of(string status)
    {
        string line = PlainTextWriter.EscapeToOneLine(status);
        return line.Length > MaxChars ? $"{line[..MaxChars]}..." : line;
    }
}
