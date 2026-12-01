namespace LouisAgent.SiteNow.Reading.Open;

/// <summary>
/// Reads the work log's open table into its rows, in its own order. The done rows below it are left alone.
/// </summary>
public static class OpenReader
{
    /// <summary>The heading the open table stands under, "## Open (111)".</summary>
    private const string OpenHeading = "## Open";

    /// <summary>How the next section's heading starts, where the open table has ended.</summary>
    private const string SectionStart = "## ";

    /// <summary>Reads every open row.</summary>
    public static IReadOnlyList<OpenRow> Read(string workLog) =>
    [
        .. OpenSection(workLog)
            .Select(line => OpenRow.TryParse(line, out var row) ? row : null)
            .OfType<OpenRow>()
    ];

    /// <summary>The lines between the open table's heading and the next section's.</summary>
    private static IEnumerable<string> OpenSection(string workLog) =>
        workLog.Split('\n')
            .SkipWhile(line => !line.StartsWith(OpenHeading, StringComparison.Ordinal))
            .Skip(1)
            .TakeWhile(line => !line.StartsWith(SectionStart, StringComparison.Ordinal));
}
