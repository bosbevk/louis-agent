using LouisAgent.Choices;

namespace LouisAgent.Web.Controls.Loading;

/// <summary>
/// The outline a loader draws while its page waits, named for what is coming: lines of words, one card, or a board
/// of a card beside lines. A plain enum, as every choice is (ADR 0024).
/// </summary>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0024-choices-are-enums.md">ADR 0024: choices are enums</seealso>
public enum LoaderShape
{
    /// <summary>A heading bar and a few lines of words, for a list or a paragraph.</summary>
    [WireName("lines")] Lines,

    /// <summary>A heading bar over one card's outline, for a card or a tile.</summary>
    [WireName("window")] Window,

    /// <summary>A window beside lines, in two columns that stack on a phone, for a board such as /now's.</summary>
    [WireName("board")] Board
}
