using LouisAgent.Testing.Secrets;

namespace LouisAgent.Site.IntegrationTests.Deploy.Registry;

/// <summary>
/// What a run of the images verb printed, read back: a line for each version that stays, a line for each manifest
/// that would go, and the digests it says it deleted.
/// </summary>
public sealed record ImageListing(string[] Stays, string[] Goes, string[] Deleted)
{
    /// <summary>The digests of what stays.</summary>
    public string[] StayingDigests => [.. Stays.Select(LastWord)];

    /// <summary>The digests of what would go, in the order they are listed.</summary>
    public string[] GoingDigests => [.. Goes.Select(LastWord)];

    /// <summary>Reads what a run printed.</summary>
    public static ImageListing From(ScriptRun run)
    {
        string[] lines = run.Output.ReplaceLineEndings("\n").Split('\n');
        return new ImageListing(LinesUnder(lines, "Stays:"), LinesUnder(lines, "Would go:"),
            [.. lines.Where(line => line.StartsWith("Deleted sha256:", StringComparison.Ordinal)).Select(LastWord)]);
    }

    /// <summary>The line of a version that stays.</summary>
    public string LineOf(StoredVersion version) =>
        Stays.Single(line => line.EndsWith(version.Index, StringComparison.Ordinal));

    /// <summary>The indented lines under a heading.</summary>
    private static string[] LinesUnder(string[] lines, string heading) =>
    [
        .. lines.SkipWhile(line => !line.StartsWith(heading, StringComparison.Ordinal)).Skip(1)
            .TakeWhile(line => line.StartsWith("  ", StringComparison.Ordinal)).Select(line => line.Trim())
    ];

    /// <summary>The digest a line ends with.</summary>
    private static string LastWord(string line) => line.Split(' ')[^1];
}
