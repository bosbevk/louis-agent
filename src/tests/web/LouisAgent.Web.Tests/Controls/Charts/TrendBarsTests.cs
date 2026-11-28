using LouisAgent.Web.Controls.Charts;
using LouisAgent.Web.Controls.Switches;

namespace LouisAgent.Web.Tests.Controls.Charts;

/// <summary>
/// A short trend of linked bars, each as tall as its count's share of its whole, the current one filled; and a
/// switch of linked pills, the open one marked for a screen reader too.
/// </summary>
public class TrendBarsTests
{
    [Test]
    public void EachBar_IsALink_AsTallAsItsShare()
    {
        using var ctx = new BunitContext();
        TrendBar[] bars =
        [
            new("Run of 1 May", 2, 4, "runs/a", false), new("Run of 2 May", 5, 5, "runs/b", true),
            new("Run of 3 May", 0, 0, "runs/c", false)
        ];

        var trend = ctx.Render<TrendBars>(p => p
            .Add(chart => chart.Bars, bars).Add(chart => chart.Label, "Passed in the last runs")
            .Add(chart => chart.Tallest, 80));

        var links = trend.FindAll("a.trend-bar");
        Assert.Multiple(() =>
        {
            Assert.That(trend.Find("[role=img]").GetAttribute("aria-label"), Is.EqualTo("Passed in the last runs"));
            Assert.That(links.Select(link => link.GetAttribute("style")),
                Is.EqualTo(new[] { "height: 40px", "height: 80px", "height: 4px" }));
            Assert.That(links[1].ClassList, Does.Contain("is-current"));
            Assert.That(links[0].GetAttribute("aria-label"), Is.EqualTo("Run of 1 May"));
            Assert.That(trend.FindAll(".trend-count").Select(count => count.TextContent),
                Is.EqualTo(new[] { "2", "5", "0" }));
        });
    }

    [Test]
    public void TheSwitch_MarksTheOpenLink()
    {
        using var ctx = new BunitContext();

        var open = ctx.Render<SwitchLink>(p => p.Add(link => link.Href, "r/2").Add(link => link.Current, true)
            .AddChildContent("Repeat 2"));
        var other = ctx.Render<SwitchLink>(p => p.Add(link => link.Href, "r/1").AddChildContent("Repeat 1"));
        var switcher = ctx.Render<LinkSwitch>(p => p.Add(nav => nav.Label, "Repeats").AddChildContent("<a>x</a>"));

        Assert.Multiple(() =>
        {
            Assert.That(open.Find("a").GetAttribute("aria-current"), Is.EqualTo("page"));
            Assert.That(open.Find("a").ClassList, Does.Contain("is-current"));
            Assert.That(other.Find("a").HasAttribute("aria-current"), Is.False);
            Assert.That(switcher.Find("nav.link-switch").GetAttribute("aria-label"), Is.EqualTo("Repeats"));
        });
    }
}
