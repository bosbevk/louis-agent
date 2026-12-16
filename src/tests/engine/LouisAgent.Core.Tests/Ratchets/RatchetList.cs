namespace LouisAgent.Core.Tests.Ratchets;

/// <summary>
/// The files a ratchet test still lets through, read from the list beside it. It says which files are not on the
/// list yet and which listed ones no longer need to be (ADR 0123).
/// </summary>
internal sealed class RatchetList
{
    /// <summary>A list of the files it was read with.</summary>
    private RatchetList(IReadOnlySet<string> files) => Files = files;

    /// <summary>The files on the list.</summary>
    public IReadOnlySet<string> Files { get; }

    /// <summary>Reads the list from its file, leaving comment and blank lines out; no file is an empty list.</summary>
    public static RatchetList From(string path) =>
        new(File.Exists(path)
            ? File.ReadAllLines(path).Select(line => line.Trim())
                .Where(line => line.Length > 0 && !line.StartsWith('#')).ToHashSet()
            : []);

    /// <summary>The files given that are not on the list, in ordinal order.</summary>
    public string[] FindUnlisted(IEnumerable<string> files) =>
        [.. files.Where(file => !Files.Contains(file)).Order(StringComparer.Ordinal)];

    /// <summary>The listed files that are not among the files given, in ordinal order.</summary>
    public string[] FindStale(IEnumerable<string> files) =>
        [.. Files.Except(files).Order(StringComparer.Ordinal)];
}
