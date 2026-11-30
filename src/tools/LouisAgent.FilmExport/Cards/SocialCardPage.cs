using LouisAgent.Choices;

namespace LouisAgent.FilmExport.Cards;

/// <summary>
/// The share card's page: its template, from the file beside this one, standing on the site's own street, at night
/// for the dark card and at dusk for the light one.
/// </summary>
/// <remarks>
/// The street is the very picture the landing draws, read from the site's web root, so the card changes when the
/// street does and nothing has to start the site to draw it.
/// </remarks>
public static class SocialCardPage
{
    /// <summary>Where the street's picture goes in the template.</summary>
    private const string StreetHole = "{street}";

    /// <summary>Where the card's look goes in the template, as the class its page reads.</summary>
    private const string LookHole = "{look}";

    /// <summary>The template's file, from the repo's root.</summary>
    public const string TemplatePath = "src/tools/LouisAgent.FilmExport/Cards/social-card.html";

    /// <summary>The folder of the landing's pictures, from the repo's root.</summary>
    private const string LandingPictures = "src/site/LouisAgent.Site/wwwroot/images/landing";

    /// <summary>The card's size in points, the size and shape Facebook and LinkedIn ask a link preview for.</summary>
    public const int Width = 1200, Height = 630;

    /// <summary>The street a card in this look stands on: the night one for dark, dusk for light.</summary>
    public static string StreetOf(CardLook look) => look switch
    {
        CardLook.Dark => $"{LandingPictures}/street-night.svg",
        CardLook.Light => $"{LandingPictures}/street-dusk.svg",
        _ => throw new ArgumentOutOfRangeException(nameof(look))
    };

    /// <summary>The template with the street's picture, as a data address, in its place, in this look.</summary>
    public static string Fill(string template, byte[] street, CardLook look) =>
        template.Replace(StreetHole, $"data:image/svg+xml;base64,{Convert.ToBase64String(street)}",
                StringComparison.Ordinal)
            .Replace(LookHole, look.Wire(), StringComparison.Ordinal);
}
