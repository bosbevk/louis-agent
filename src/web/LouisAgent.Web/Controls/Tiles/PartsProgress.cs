using System.Globalization;

namespace LouisAgent.Web.Controls.Tiles;

/// <summary>
/// How many of a piece of work's named parts are in, for the thin bar a <see cref="Tile"/> draws under its words. The
/// site gives the words a screen reader reads, such as "5 of 8 parts in", the way it gives a tile's status words.
/// </summary>
/// <param name="In">How many parts are in.</param>
/// <param name="Planned">How many parts the work names in all; none or fewer means there is nothing to measure.</param>
/// <param name="Words">What the bar says in words, for a screen reader.</param>
public sealed record PartsProgress(int In, int Planned, string Words)
{
    /// <summary>Whether there are parts to measure; a piece that names none draws no bar.</summary>
    public bool HasParts => Planned > 0;

    /// <summary>The share of the parts that are in, as a percentage from 0 to 100, past the plan full.</summary>
    public double Percent => HasParts ? Math.Clamp(In, 0, Planned) * 100.0 / Planned : 0;

    /// <summary>How far the bar is filled, as the style that sets its width.</summary>
    public string FillWidth => $"width: {Percent.ToString("0.#", CultureInfo.InvariantCulture)}%";
}
