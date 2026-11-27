namespace LouisAgent.Web.Controls.Figures;

/// <summary>One bar of a <see cref="BarList"/>: what it counts, and how many.</summary>
/// <param name="Name">What the bar counts, beside it.</param>
/// <param name="Count">How many, after it.</param>
public sealed record BarItem(string Name, int Count);
