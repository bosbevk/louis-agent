namespace LouisAgent.Web.Controls.Charts;

/// <summary>
/// One bar of a <see cref="TrendBars"/>: what it is, said to a screen reader, its count of its whole, where it links
/// to, and whether it is the current one.
/// </summary>
public sealed record TrendBar(string Name, int Count, int Of, string Href, bool Current);
