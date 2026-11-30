using LouisAgent.Choices;

namespace LouisAgent.FilmExport.Cards;

/// <summary>
/// The share card's two looks, as After hours has them: dusk with dark words, or night with white ones.
/// </summary>
public enum CardLook
{
    /// <summary>The street at dusk, with dark words on its pale sky.</summary>
    [WireName("light")] Light,

    /// <summary>The street at night, with white words on its dark sky.</summary>
    [WireName("dark")] Dark
}
