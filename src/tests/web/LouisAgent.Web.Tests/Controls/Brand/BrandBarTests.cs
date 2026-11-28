using LouisAgent.Web.Controls.Brand;
using LouisAgent.Web.Controls.Facts;
using LouisAgent.Web.Controls.Menu;

namespace LouisAgent.Web.Tests.Controls.Brand;

/// <summary>
/// A business's head and foot: its brand's mark, name and tagline with what follows it, a row of its pages as
/// buttons with the open one marked, and a quiet list of its facts.
/// </summary>
public class BrandBarTests
{
    [Test]
    public void ABar_ShowsItsBrand_AndWhatFollowsIt()
    {
        using var ctx = new BunitContext();

        var bar = ctx.Render<BrandBar>(p => p
            .Add(b => b.Name, "Seemeeu").Add(b => b.Tagline, "Guesthouse").Add(b => b.Mark, "<svg></svg>")
            .Add(b => b.Class, "mock-header").AddChildContent("<nav>x</nav>"));
        var plain = ctx.Render<BrandBar>(p => p.Add(b => b.Name, "Seemeeu"));

        Assert.Multiple(() =>
        {
            Assert.That(bar.Find("div.brand-bar").ClassList, Does.Contain("mock-header"));
            Assert.That(bar.Find(".brand-bar-mark").GetAttribute("aria-hidden"), Is.EqualTo("true"));
            Assert.That(bar.Find(".brand-bar-name").TextContent, Is.EqualTo("Seemeeu"));
            Assert.That(bar.Find(".brand-bar-tagline").TextContent, Is.EqualTo("Guesthouse"));
            Assert.That(bar.Find(".brand-bar > nav").TextContent, Is.EqualTo("x"));
            Assert.That(plain.FindAll(".brand-bar-mark, .brand-bar-tagline"), Is.Empty);
        });
    }

    [Test]
    public void TheButtons_MarkTheOpenPage_AndGoWherePressed()
    {
        using var ctx = new BunitContext();
        string? went = null;
        PageEntry[] pages = [new("Home", "/"), new("Stay", "/stay")];

        var buttons = ctx.Render<MenuButtons>(p => p
            .Add(menu => menu.Pages, pages).Add(menu => menu.Current, "/stay").Add(menu => menu.Class, "mock-nav")
            .Add(menu => menu.OnGo, (string path) => went = path));
        buttons.FindAll("button")[0].Click();

        var all = buttons.FindAll("span.menu-buttons.mock-nav button.menu-button");
        Assert.Multiple(() =>
        {
            Assert.That(all.Select(button => button.TextContent), Is.EqualTo(new[] { "Home", "Stay" }));
            Assert.That(all[1].ClassList, Does.Contain("is-current"));
            Assert.That(all[1].GetAttribute("aria-current"), Is.EqualTo("page"));
            Assert.That(all[0].HasAttribute("aria-current"), Is.False);
            Assert.That(went, Is.EqualTo("/"));
        });
    }

    [Test]
    public void TheFacts_AreAQuietList_OrNothingWhenThereAreNone()
    {
        using var ctx = new BunitContext();

        var facts = ctx.Render<FactList>(p => p.Add(list => list.Facts, ["Open daily", "Free parking"]));
        var none = ctx.Render<FactList>(p => p.Add(list => list.Facts, []));

        Assert.Multiple(() =>
        {
            Assert.That(facts.FindAll("ul.fact-list li").Select(li => li.TextContent),
                Is.EqualTo(new[] { "Open daily", "Free parking" }));
            Assert.That(none.Markup.Trim(), Is.Empty);
        });
    }
}
