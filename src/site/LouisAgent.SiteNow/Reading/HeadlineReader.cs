namespace LouisAgent.SiteNow.Reading;

/// <summary>
/// Cuts a row's words down to the short headline a visitor reads, so the page shows "Flat has no depth" and not the
/// whole row. The work log's open rows and its done rows are cut the same way.
/// </summary>
/// <remarks>
/// Plain string methods, one small step each: where the details start, the notes about the item, and the length
/// a tile's title holds. A pattern would hide the order of those steps.
/// </remarks>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0057-regex-is-the-last-option.md">ADR 0057: a regular expression is the last option</seealso>
public static class HeadlineReader
{
    /// <summary>The most a headline holds, so it fits on a tile's title.</summary>
    public const int Limit = 60;

    /// <summary>What stands between a headline and a note about it, and between the clauses of a headline.</summary>
    private const string ClauseBreak = ", ";

    /// <summary>How an aside opens, as in "The class chart, redone (Louis's approved design)".</summary>
    private const string AsideStart = " (";

    /// <summary>How a parent's row says its children are all in, as in "all three children done".</summary>
    private const string ChildrenDoneNote = " children done";

    /// <summary>Where a row's headline ends at the latest: its first colon or semicolon.</summary>
    private static readonly char[] HeadlineEnds = [':', ';'];

    /// <summary>The notes a parent's row writes about itself after its headline.</summary>
    private static readonly string[] ParentNotes = ["closed", "the parent"];

    /// <summary>
    /// The row's words before its colon or its first aside, without the note that says whose child it is, that it is
    /// a parent or that it closed, and never longer than a tile's title holds.
    /// </summary>
    public static string Read(string what) => Shortened(WithoutNote(FirstPart(what)));

    /// <summary>The words up to the row's first colon, or up to an aside when one comes sooner.</summary>
    private static string FirstPart(string what)
    {
        int end = what.IndexOfAny(HeadlineEnds);
        int aside = what.IndexOf(AsideStart, StringComparison.Ordinal);
        int first = new[] { end, aside }.Where(at => at >= 0).DefaultIfEmpty(what.Length).Min();
        return what[..first];
    }

    /// <summary>
    /// Cuts the headline at the first comma whose clause is a note about the item, such as "<c>F169</c>'s fourth child",
    /// "the parent" or "closed", so a comma that belongs to the headline, as in "The card, the brand and the close",
    /// stays.
    /// </summary>
    private static string WithoutNote(string words)
    {
        string[] clauses = words.Split(ClauseBreak);
        int note = Array.FindIndex(clauses, 1, IsNote);
        return note < 0 ? words : string.Join(ClauseBreak, clauses[..note]);
    }

    /// <summary>
    /// A clause is a note when it says the item is a parent, that it closed or its children are done, or when it
    /// names another item.
    /// </summary>
    private static bool IsNote(string clause) =>
        ParentNotes.Contains(clause) ||
        clause.EndsWith(ChildrenDoneNote, StringComparison.Ordinal) ||
        clause.Split(' ').Any(word => ItemId.LengthAtStart(word) > 0);

    /// <summary>
    /// A headline too long for a tile ends at the last whole clause that fits, so it never stops on a dangling word,
    /// and only when its first clause alone is too long, at the last whole word.
    /// </summary>
    /// <remarks>Guard clauses, one per way it can end, from the whole headline down to a cut word.</remarks>
    private static string Shortened(string words)
    {
        string trimmed = words.Trim();
        if (trimmed.Length <= Limit) return trimmed;

        // The last clause break that leaves the headline within the limit.
        int lastClause = trimmed.LastIndexOf(ClauseBreak, Limit - 1, StringComparison.Ordinal);
        if (lastClause > 0) return trimmed[..lastClause];

        int lastSpace = trimmed.LastIndexOf(' ', Limit);
        if (lastSpace > 0) return trimmed[..lastSpace].TrimEnd(',');

        return trimmed[..Limit];
    }
}
