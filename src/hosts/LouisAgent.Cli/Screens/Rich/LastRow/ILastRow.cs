using Spectre.Console;

namespace LouisAgent.Cli.Screens.Rich.LastRow;

/// <summary>
/// What stands under everything else on the screen for a while: it is taken away, something is written above it, and it
/// is drawn again.
/// </summary>
/// <remarks>
/// Strategy: what turns and what a person types differ only in how they look and in what stays of them, so whoever
/// writes above the last row needs to know nothing of either.
/// </remarks>
internal interface ILastRow
{
    /// <summary>What stays on the screen when the chat goes on under it, which can be nothing.</summary>
    IReadOnlyList<(string Text, Style Style)> Stays { get; }

    /// <summary>How it looks in a window of this size, or none where it has no room.</summary>
    /// <param name="width">How many cells fit on a row.</param>
    /// <param name="height">How many rows the window has.</param>
    DrawnRows? Draw(int width, int height);
}
