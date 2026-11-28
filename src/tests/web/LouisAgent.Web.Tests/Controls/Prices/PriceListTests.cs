using LouisAgent.Web.Controls.Prices;

namespace LouisAgent.Web.Tests.Controls.Prices;

/// <summary>
/// A list of prices as a printed menu sets it: groups under their titles, each line a name, a dotted leader and its
/// price, with any words under it; a site's own class gives the list a look of its own.
/// </summary>
public class PriceListTests
{
    [Test]
    public void ALine_RunsALeaderFromItsName_ToItsPrice()
    {
        using var ctx = new BunitContext();

        var line = ctx.Render<PriceLine>(p => p
            .Add(item => item.Name, "Bobotie").Add(item => item.Price, "R145").AddChildContent("With yellow rice."));

        Assert.Multiple(() =>
        {
            Assert.That(line.Find("li.price-line .price-line-name").TextContent, Is.EqualTo("Bobotie"));
            Assert.That(line.Find(".price-line-leader").GetAttribute("aria-hidden"), Is.EqualTo("true"));
            Assert.That(line.Find(".price-line-price").TextContent, Is.EqualTo("R145"));
            Assert.That(line.Find(".price-line-words").TextContent, Is.EqualTo("With yellow rice."));
        });
    }

    [Test]
    public void AGroup_StandsUnderItsTitle_AndTheListTakesTheSitesClass()
    {
        using var ctx = new BunitContext();

        var group = ctx.Render<PriceGroup>(p => p.Add(g => g.Title, "Mains").AddChildContent("<li>x</li>"));
        var list = ctx.Render<PriceList>(p => p.Add(l => l.Class, "mock-menu").AddChildContent("<div>x</div>"));

        Assert.Multiple(() =>
        {
            Assert.That(group.Find(".price-group h4.price-group-title").TextContent, Is.EqualTo("Mains"));
            Assert.That(group.Find("ul.price-lines li").TextContent, Is.EqualTo("x"));
            Assert.That(list.Find("div.price-list").ClassList, Does.Contain("mock-menu"));
        });
    }
}
