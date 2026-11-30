using LouisAgent.FilmExport.Cards;

namespace LouisAgent.FilmExport.Tests;

/// <summary>
/// The share card is the landing's street after hours, drawn from the site's own street pictures: at night for the
/// dark card and at dusk for the light one, with the landing's opening line over it and one lit window.
/// </summary>
public class SocialCardPageTests
{
    /// <summary>
    /// The street goes into its place as a picture's data address, the look as a class, and no hole is left.
    /// </summary>
    [Test]
    public void TheStreet_StandsInItsPlace_AndNoHoleIsLeft()
    {
        const string template = "<body class=\"{look}\"><img class=\"street\" src=\"{street}\"><p>louis-agent</p>";
        byte[] street = [1, 2, 3];

        string page = SocialCardPage.Fill(template, street, CardLook.Dark);

        Assert.Multiple(() =>
        {
            Assert.That(page, Does.Not.Contain("{street}").And.Not.Contain("{look}"));
            Assert.That(page, Does.Contain("src=\"data:image/svg+xml;base64,AQID\""));
            Assert.That(page, Does.Contain("<body class=\"dark\">"));
        });
    }

    /// <summary>
    /// The dark card stands on the street at night and the light one on it at dusk, the site's own pictures.
    /// </summary>
    [TestCase(CardLook.Dark, "street-night.svg")]
    [TestCase(CardLook.Light, "street-dusk.svg")]
    public void EachLook_StandsOnTheSitesStreet(CardLook look, string picture)
    {
        string path = SocialCardPage.StreetOf(look);

        Assert.Multiple(() =>
        {
            Assert.That(path, Does.EndWith($"wwwroot/images/landing/{picture}"));
            Assert.That(File.Exists(Path.Combine(TestPaths.RepoRoot, path)), Is.True, path);
        });
    }

    /// <summary>
    /// The card shows the mark once, as the name's o, a plain dot with no l in it, since the mark never stands beside
    /// the name as well as inside it (the brand guide); its words are the landing's opening line, its one lit window
    /// is the guesthouse's, and its foot is the address alone, with no dot between words.
    /// </summary>
    [Test]
    public void TheCard_HasOneMark_TheOpeningLine_OneLitWindow_AndTheAddressAlone()
    {
        string template = File.ReadAllText(Path.Combine(TestPaths.RepoRoot, SocialCardPage.TemplatePath));
        string body = template[template.IndexOf("<body", StringComparison.Ordinal)..];

        Assert.Multiple(() =>
        {
            Assert.That(body.Split("class=\"mark\"").Length - 1, Is.EqualTo(1), "one mark");
            Assert.That(template, Does.Not.Contain(".mark::after"), "a plain dot");
            Assert.That(body.Split("{street}").Length - 1, Is.EqualTo(1), "one street");
            Assert.That(body, Does.Contain("Your doors close at five.").And.Contain("Your website doesn't."));
            Assert.That(body.Split("class=\"window\"").Length - 1, Is.EqualTo(1), "one lit window");
            Assert.That(body, Does.Contain("<p class=\"foot\">louis-agent.dev</p>"));
            Assert.That(body, Does.Not.Contain("·"));
        });
    }

    /// <summary>The site's link preview says in words what its card shows, for someone who can't see it.</summary>
    [Test]
    public void TheSitesCardText_SaysWhatTheCardShows()
    {
        string index =
            File.ReadAllText(Path.Combine(TestPaths.RepoRoot, "src/site/LouisAgent.Site/wwwroot/index.html"));
        int at = index.IndexOf("property=\"og:image:alt\"", StringComparison.Ordinal);
        string tag = index[at..index.IndexOf("/>", at, StringComparison.Ordinal)];

        Assert.That(tag, Does.Contain("street").And.Contain("lit window")
            .And.Contain("Your doors close at five. Your website doesn't."));
    }
}
