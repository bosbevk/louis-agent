namespace LouisAgent.Core.Audit.Files.Segments;

/// <summary>The audit record's monthly files: which one a moment writes to, and which is the newest.</summary>
public static class AuditMonths
{
    private const string Pattern = "audit-????-??.jsonl";

    /// <summary>The month's file, by the UTC month of the moment, such as audit-2026-12.jsonl.</summary>
    public static string FileName(DateTimeOffset at) => $"audit-{at.UtcDateTime:yyyy-MM}.jsonl";

    /// <summary>The folder's monthly files, oldest first, in the order the chain runs through them.</summary>
    public static IEnumerable<string> All(string folder) =>
        Directory.EnumerateFiles(folder, Pattern).Order(StringComparer.Ordinal);

    /// <summary>The newest month's file in the folder, or null when it holds none.</summary>
    public static string? Latest(string folder) => All(folder).LastOrDefault();

    /// <summary>
    /// The file a write at this moment goes to: the moment's month, or a newer month's file already there, so a
    /// clock behind another writer's never writes into a month the chain has left.
    /// </summary>
    public static string Target(string folder, string? latest, DateTimeOffset at)
    {
        string month = Path.Combine(folder, FileName(at));
        return latest is not null && string.CompareOrdinal(latest, month) > 0 ? latest : month;
    }
}
