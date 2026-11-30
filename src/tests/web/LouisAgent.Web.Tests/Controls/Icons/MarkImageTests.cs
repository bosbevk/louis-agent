using LouisAgent.Web.Controls.Icons;

namespace LouisAgent.Web.Tests.Controls.Icons;

/// <summary>
/// A mark drawn from a site's own file, such as a business's logo: an image a screen reader passes over, since the
/// name beside it already says whose it is.
/// </summary>
public class MarkImageTests
{
    [Test]
    public void AMark_IsItsFile_AndAScreenReaderPassesOverIt()
    {
        using var ctx = new BunitContext();

        var mark = ctx.Render<MarkImage>(p => p.Add(image => image.Src, "images/showroom/seemeeu-mark.svg"))
            .Find("img.mark-image");

        Assert.Multiple(() =>
        {
            Assert.That(mark.GetAttribute("src"), Is.EqualTo("images/showroom/seemeeu-mark.svg"));
            Assert.That(mark.GetAttribute("alt"), Is.Empty);
            Assert.That(mark.ClassList, Is.EquivalentTo(new[] { "mark-image" }));
        });
    }

    /// <summary>
    /// A site may give the mark a class of its own, for a one-off look such as a picture cropped on a phone (ADR
    /// 0125): it stands on the image after the mark's own.
    /// </summary>
    [Test]
    public void AMark_TakesTheSitesClass_AfterItsOwn()
    {
        using var ctx = new BunitContext();

        var mark = ctx.Render<MarkImage>(p => p
                .Add(image => image.Src, "images/landing/street-morning.svg")
                .Add(image => image.Class, "landing-morning"))
            .Find("img");

        Assert.That(mark.ClassList, Is.EqualTo(new[] { "mark-image", "landing-morning" }));
    }
}
