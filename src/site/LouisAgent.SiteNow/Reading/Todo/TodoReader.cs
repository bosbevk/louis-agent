namespace LouisAgent.SiteNow.Reading.Todo;

/// <summary>
/// Reads the TODO's open table into its rows, in the TODO's own order: each item's id, its headline and the parts it
/// names. The other sections, such as the known limitations, are left alone.
/// </summary>
/// <remarks>
/// A pure function on the file's text, so it is tested on a copy of the real TODO with no network.
/// </remarks>
public static class TodoReader
{
    /// <summary>The heading the open table stands under, "## Open (111)".</summary>
    private const string OpenHeading = "## Open";

    /// <summary>How the next section's heading starts, where the open table has ended.</summary>
    private const string SectionStart = "## ";

    /// <summary>Reads every open row.</summary>
    public static IReadOnlyList<OpenRow> Read(string todo) =>
    [
        .. OpenSection(todo)
            .Select(line => OpenRow.TryParse(line, out var row) ? row : null)
            .OfType<OpenRow>()
    ];

    /// <summary>The lines between the open table's heading and the next section's.</summary>
    private static IEnumerable<string> OpenSection(string todo) =>
        todo.Split('\n')
            .SkipWhile(line => !line.StartsWith(OpenHeading, StringComparison.Ordinal))
            .Skip(1)
            .TakeWhile(line => !line.StartsWith(SectionStart, StringComparison.Ordinal));
}
