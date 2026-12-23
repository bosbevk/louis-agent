using LouisAgent.Abstractions.Messages;
using LouisAgent.Cli.Looks;

namespace LouisAgent.Cli.Screens.Plain;

/// <summary>What is working in the program, as plain rows of text whose columns stand under each other.</summary>
internal static class PlainTable
{
    /// <summary>The space between two columns.</summary>
    private const string Gap = "   ";

    /// <summary>
    /// A row for each part, with nothing in it hidden. The columns are counted in letters, so beside letters two cells
    /// wide they stand a little out of line.
    /// </summary>
    public static IEnumerable<string> RowsOf(IReadOnlyList<CliStatus> parts)
    {
        var rows = parts.Select(part => (Name: VisibleText.Escape(part.Name), Word: VisibleText.Escape(part.Word),
            Note: VisibleText.Escape(part.Note ?? ""))).ToList();
        int name = rows.Select(row => row.Name.Length).DefaultIfEmpty().Max();
        int word = rows.Select(row => row.Word.Length).DefaultIfEmpty().Max();
        return rows.Select(row => $"  {row.Name.PadRight(name)}{Gap}{row.Word.PadRight(word)}{Gap}{row.Note}".TrimEnd());
    }
}
