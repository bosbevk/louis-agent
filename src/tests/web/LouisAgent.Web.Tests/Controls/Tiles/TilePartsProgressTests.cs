using LouisAgent.Web.Controls.Tiles;

namespace LouisAgent.Web.Tests.Controls.Tiles;

/// <summary>
/// A tile can show how many of its named parts are in, as a thin bar under its words: filled to the share, with the
/// site's words and the numbers for a screen reader, and no bar for work that names no parts.
/// </summary>
public class TilePartsProgressTests
{
    /// <summary>Five of eight parts in fills the bar to 62.5% and says "5 of 8 parts in" to a screen reader.</summary>
    [Test]
    public void ATile_WithPartsProgress_DrawsABarFilledToItsShare()
    {
        using var ctx = new BunitContext();

        var cut = ctx.Render<Tile>(parameters => parameters
            .Add(tile => tile.Title, "Flat has no depth")
            .Add(tile => tile.Parts, new PartsProgress(5, 8, "5 of 8 parts in")));

        var bar = cut.Find("article .tile-parts");
        Assert.Multiple(() =>
        {
            Assert.That(bar.GetAttribute("role"), Is.EqualTo("meter"));
            Assert.That(bar.GetAttribute("aria-valuetext"), Is.EqualTo("5 of 8 parts in"));
            Assert.That(bar.GetAttribute("aria-valuenow"), Is.EqualTo("5"));
            Assert.That(bar.GetAttribute("aria-valuemax"), Is.EqualTo("8"));
            Assert.That(bar.QuerySelector(".tile-parts-fill")!.GetAttribute("style"), Does.Contain("width: 62.5%"));
        });
    }

    /// <summary>A tile with no progress, or with work that names no parts, draws no bar.</summary>
    [TestCase(false)]
    [TestCase(true)]
    public void ATile_WithoutParts_DrawsNoBar(bool withEmptyProgress)
    {
        using var ctx = new BunitContext();

        var cut = ctx.Render<Tile>(parameters => parameters
            .Add(tile => tile.Title, "Backups")
            .Add(tile => tile.Parts, withEmptyProgress ? new PartsProgress(0, 0, "No parts") : null));

        Assert.That(cut.FindAll(".tile-parts"), Is.Empty);
    }

    /// <summary>The share is clamped, so parts past the plan fill the bar and no more.</summary>
    [Test]
    public void PartsProgress_PastThePlan_FillsTheBarFull() =>
        Assert.That(new PartsProgress(9, 8, "9 of 8").Percent, Is.EqualTo(100));
}
