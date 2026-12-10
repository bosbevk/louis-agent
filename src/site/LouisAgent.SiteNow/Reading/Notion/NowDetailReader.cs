namespace LouisAgent.SiteNow.Reading.Notion;

/// <summary>Turns Notion's progress and fix notes into short, readable details for the public board.</summary>
public static class NowDetailReader
{
    private const int Limit = 180;
    private static readonly string[] Sections = [
        "Area:", "Symptom:", "Cause:", "Fix:", "Confirmed:", "Impact:", "Tests:", "Source record:"
    ];

    /// <summary>Uses the progress note on open work and the cause on a completed fix, when one is recorded.</summary>
    public static string? Read(string status, string kind, string phaseDetail, string fixDetails)
    {
        bool isFix = kind.Equals("Fix", StringComparison.OrdinalIgnoreCase);
        string detail = isFix && status.Equals("Done", StringComparison.OrdinalIgnoreCase)
            ? CauseOrSymptom(fixDetails)
            : phaseDetail;
        if (string.IsNullOrWhiteSpace(detail)) return null;

        string clean = string.Join(' ', detail.Replace(';', '.').Replace(':', '.')
            .Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        if (clean.StartsWith("Now, ", StringComparison.OrdinalIgnoreCase)) clean = clean[5..];
        if (clean.Length <= Limit) return clean;

        int lastSpace = clean.LastIndexOf(' ', Limit - 1);
        return clean[..(lastSpace > 0 ? lastSpace : Limit)].TrimEnd('.', ',', ';', ':') + "…";
    }

    private static string CauseOrSymptom(string details)
    {
        string section = Section(details, "Cause: ");
        return section.Length > 0 ? section : Section(details, "Symptom: ");
    }

    private static string Section(string details, string label)
    {
        int start = details.IndexOf(label.TrimEnd(), StringComparison.OrdinalIgnoreCase);
        if (start < 0) return "";

        start += label.TrimEnd().Length;
        int end = details.Length;
        while (start < details.Length && char.IsWhiteSpace(details[start])) start++;
        foreach (string next in Sections)
        {
            int at = details.IndexOf(next, start, StringComparison.OrdinalIgnoreCase);
            if (at >= 0 && at < end) end = at;
        }

        return details[start..end].Trim().TrimEnd(';', ' ');
    }
}
