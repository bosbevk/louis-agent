using LouisAgent.Choices;
using LouisAgent.Web.Components.Areas.Themes;
using LouisAgent.Web.Testing.Sites;

namespace LouisAgent.Web.Tests.Testing;

/// <summary>
/// The look a site's page opens in, read off its file and worked out from its areas, now with whether its style
/// follows the visitor's clock, so a site's test can hold the two together.
/// </summary>
public class IndexLookTests
{
    private string _site = null!;

    /// <summary>A site folder of its own for each test, with a <c>wwwroot</c> to write its page into.</summary>
    [SetUp]
    public void Site()
    {
        _site = Directory.CreateTempSubdirectory("louis-index-look-").FullName;
        Directory.CreateDirectory(Path.Combine(_site, "wwwroot"));
    }

    /// <summary>Deletes it, whatever happened.</summary>
    [TearDown]
    public void Tidy() => Directory.Delete(_site, recursive: true);

    /// <summary>A page that asks for its style by the clock says so, beside its theme and style.</summary>
    [Test]
    public void APageByTheClock_IsReadAsByTheClock()
    {
        Page("""<html lang="en" data-theme="after-hours" data-style="light" data-style-by="clock">""");

        Assert.That(IndexLook.Of(_site),
            Is.EqualTo(new IndexLook("after-hours", SiteStyle.Light.Wire(), ByClock: true)));
    }

    /// <summary>A page without the attribute is not by the clock.</summary>
    [Test]
    public void APageWithoutTheAttribute_IsNotByTheClock()
    {
        Page("""<html lang="en" data-theme="glass" data-style="light">""");

        Assert.That(IndexLook.Of(_site), Is.EqualTo(new IndexLook("glass", SiteStyle.Light.Wire(), ByClock: false)));
    }

    /// <summary>
    /// Areas that name the style by the clock want a page that says so, and areas that don't, one that doesn't.
    /// </summary>
    [Test]
    public void TheAreas_SayWhetherThePageIsByTheClock()
    {
        Assert.Multiple(() =>
        {
            Assert.That(IndexLook.For(areas => areas.StyleByClock()).ByClock, Is.True);
            Assert.That(IndexLook.For(areas => areas.Chat()).ByClock, Is.False);
        });
    }

    /// <summary>Writes the site's page with this tag on top and an empty body.</summary>
    private void Page(string htmlTag) =>
        File.WriteAllText(Path.Combine(_site, "wwwroot", "index.html"),
            $"<!DOCTYPE html>\n{htmlTag}\n<head></head>\n<body></body>\n</html>\n");
}
