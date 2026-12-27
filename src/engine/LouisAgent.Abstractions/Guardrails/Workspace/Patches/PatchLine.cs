using System.Text;

namespace LouisAgent.Abstractions.Guardrails.Workspace.Patches;

/// <summary>One line of a patch as its words read, without its line end and any colours a setting adds.</summary>
internal static class PatchLine
{
    /// <summary>What starts a colour code.</summary>
    public const char Escape = '\u001b';

    /// <summary>What ends a colour code.</summary>
    private const char ColourEnd = 'm';

    /// <summary>The line that starts at this place.</summary>
    public static string At(string patch, int at)
    {
        string line = patch[at..EndOf(patch, at)].TrimEnd('\r', '\n');
        return line.Contains(Escape) ? WithoutColours(line) : line;
    }

    /// <summary>Where the line that starts at this place ends, its line break taken in.</summary>
    public static int EndOf(string patch, int at)
    {
        int lineBreak = patch.IndexOf('\n', at);
        return lineBreak < 0 ? patch.Length : lineBreak + 1;
    }

    /// <summary>The line with every colour code out; git escapes one that is part of a name.</summary>
    private static string WithoutColours(string line)
    {
        var words = new StringBuilder();
        int at = 0;
        while (at < line.Length)
        {
            int code = line.IndexOf(Escape, at);
            int end = code < 0 ? -1 : line.IndexOf(ColourEnd, code);
            if (end < 0) break;
            words.Append(line, at, code - at);
            at = end + 1;
        }

        return words.Append(line, at, line.Length - at).ToString();
    }
}
