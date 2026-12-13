namespace LouisAgent.SiteNow.Reading.Planning;

/// <summary>Turns Planning's progress and fix notes into short, readable details for the public board.</summary>
public static class NowDetailReader
{
    private const int Limit = 180;

    /// <summary>Fits a published note into the board without cutting the last word.</summary>
    public static string? Read(string detail)
    {
        if (string.IsNullOrWhiteSpace(detail)) return null;

        string clean = string.Join(' ', detail.Replace(';', '.').Replace(':', '.')
            .Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        if (clean.StartsWith("Now, ", StringComparison.OrdinalIgnoreCase)) clean = clean[5..];
        if (clean.Length <= Limit) return clean;

        int lastSpace = clean.LastIndexOf(' ', Limit - 1);
        return clean[..(lastSpace > 0 ? lastSpace : Limit)].TrimEnd('.', ',', ';', ':') + "…";
    }
}
