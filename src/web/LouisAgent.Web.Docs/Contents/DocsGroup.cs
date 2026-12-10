namespace LouisAgent.Web.Docs.Contents;

/// <summary>A group of a docs site's pages under one name in the menu, such as "Start" or "Understand".</summary>
public sealed record DocsGroup(string Label, IReadOnlyList<DocsEntry> Entries)
{
    /// <summary>
    /// This group with a page put right after one of its own, or the group as it is if it doesn't hold that one.
    /// </summary>
    public DocsGroup InsertAfter(DocsEntry page, DocsEntry entry)
    {
        int at = Entries.ToList().IndexOf(page);
        if (at < 0) return this;

        return this with { Entries = [.. Entries.Take(at + 1), entry, .. Entries.Skip(at + 1)] };
    }
}
