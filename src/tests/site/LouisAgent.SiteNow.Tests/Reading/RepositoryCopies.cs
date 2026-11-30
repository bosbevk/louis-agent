namespace LouisAgent.SiteNow.Tests.Reading;

/// <summary>
/// Copies of the repository's real TODO, work log and roadmap, taken on one day, that the readers' tests read. Each
/// copy sits in the Fixtures folder of the reader it belongs to.
/// </summary>
internal static class RepositoryCopies
{
    /// <summary>The day the copies were taken, so a test's window falls where it fell that day.</summary>
    public static readonly DateOnly Taken = new(2026, 11, 30);

    /// <summary>The work log as it was that day.</summary>
    public static string WorkLog => Read("WorkLog", "work-log.md");

    /// <summary>The TODO as it was that day.</summary>
    public static string Todo => Read("Todo", "todo.md");

    /// <summary>The roadmap as it was that day.</summary>
    public static string Roadmap => Read("Roadmap", "roadmap.md");

    /// <summary>One copy, from beside the tests of the reader it belongs to.</summary>
    private static string Read(string reader, string file) =>
        File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Reading", reader, "Fixtures", file));
}
