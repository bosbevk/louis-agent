using Microsoft.AspNetCore.Components;

namespace LouisAgent.Web.Controls.Charts;

/// <summary>
/// A meter of what has been used against a limit, such as a visitor's day (F7.1): its words, and a thin bar filled
/// to the share used, which a screen reader reads as a meter; the words alone when there is no limit to measure
/// against.
/// </summary>
public partial class UseMeter
{
    /// <summary>What has been used, and of what, in words.</summary>
    [Parameter, EditorRequired] public string Words { get; set; } = "";

    /// <summary>The share of the limit used, from 0; none when there is no limit.</summary>
    [Parameter] public decimal? Fraction { get; set; }

    /// <summary>The page's name for it, so a page or a test can find it; none for none.</summary>
    [Parameter] public string? Part { get; set; }

    /// <summary>The share used, as a whole percent from 0 to 100, past the limit full; none with no limit.</summary>
    private int? Percent => Fraction is { } share ? (int)Math.Round(Math.Clamp(share, 0m, 1m) * 100m) : null;

    /// <summary>How far the bar is filled.</summary>
    private string FillWidth => $"width: {Percent}%";
}
