using LouisAgent.FilmExport.Cards;
using PuppeteerSharp;

namespace LouisAgent.FilmExport.Rendering;

/// <summary>
/// Draws the share card: fills the card's page with the site's street in a look, and photographs it into a file.
/// </summary>
/// <remarks>
/// The card's own page is a template file, filled by <see cref="SocialCardPage"/>. The street is a picture in the
/// repo, so no site has to run while the card is drawn.
/// </remarks>
internal sealed class CardRenderer(IBrowser browser)
{
    /// <summary>
    /// How many pixels the card takes for each of its points: twice, so it stays sharp on sharp screens and drawn
    /// large.
    /// </summary>
    private const int CardSharpness = 2;

    /// <summary>Fills the card's page with the street, in this look, and photographs the card into this file.</summary>
    public async Task WriteAsync(string template, byte[] street, CardLook look, string path)
    {
        await using var page = await browser.NewPageAsync();
        await page.SetViewportAsync(new ViewPortOptions
        {
            Width = SocialCardPage.Width,
            Height = SocialCardPage.Height,
            DeviceScaleFactor = CardSharpness
        });
        await page.SetContentAsync(SocialCardPage.Fill(template, street, look));
        // The type comes from Google's fonts: wait until nothing more is loading, then until the fonts are in.
        await page.WaitForNetworkIdleAsync();
        await page.EvaluateExpressionAsync("document.fonts.ready");
        await page.ScreenshotAsync(path, new ScreenshotOptions { Type = ScreenshotType.Png });
    }
}
