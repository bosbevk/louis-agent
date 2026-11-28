using Microsoft.AspNetCore.Components;

namespace LouisAgent.Web.Controls.Charts;

/// <summary>
/// A short trend of bars side by side, such as how many passed in each of the last runs: each a link, as tall as
/// its count's share of its whole, its count over it, the current one filled. The whole is one picture to a screen
/// reader, said in its label.
/// </summary>
public partial class TrendBars
{
    /// <summary>The bars, oldest first.</summary>
    [Parameter, EditorRequired] public IReadOnlyList<TrendBar> Bars { get; set; } = [];

    /// <summary>What the trend shows, said to a screen reader.</summary>
    [Parameter, EditorRequired] public string Label { get; set; } = "";

    /// <summary>The tallest bar's height, in pixels.</summary>
    [Parameter] public int Tallest { get; set; } = DefaultTallest;

    /// <summary>The tallest bar's height when none is given.</summary>
    private const int DefaultTallest = 80;

    /// <summary>The least a bar stands, so one that counts none can still be pressed.</summary>
    private const int Least = 4;

    /// <summary>A bar's height: its count's share of its whole, at least the least, so none still shows.</summary>
    private string HeightOf(TrendBar bar) =>
        $"height: {Math.Max(Least, bar.Of == 0 ? 0 : Tallest * bar.Count / bar.Of)}px";
}
