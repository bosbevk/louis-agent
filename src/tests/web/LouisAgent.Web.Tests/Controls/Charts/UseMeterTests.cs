using LouisAgent.Web.Controls.Charts;
using LouisAgent.Web.Text;

namespace LouisAgent.Web.Tests.Controls.Charts;

/// <summary>
/// A meter of what has been used against a limit (F7.1 step 16): its words, and a thin bar a screen reader reads as a
/// meter when there is a limit to measure against; the words alone when there is none.
/// </summary>
public class UseMeterTests
{
    [Test]
    public void AMeterWithALimit_HasItsWords_AndABarFilledToItsShare()
    {
        using var ctx = new BunitContext();

        var meter = ctx.Render<UseMeter>(p => p.Add(m => m.Words, "Today: R0.42 of your R5.00")
            .Add(m => m.Fraction, 0.084m).Add(m => m.Part, "visitor-day"));

        var bar = meter.Find("[data-part=visitor-day] .use-meter-bar[role=meter]");
        Assert.Multiple(() =>
        {
            Assert.That(meter.Find(".use-meter-words").TextContent, Is.EqualTo("Today: R0.42 of your R5.00"));
            Assert.That(bar.GetAttribute("aria-valuenow"), Is.EqualTo("8"));
            Assert.That(bar.GetAttribute("aria-valuetext"), Is.EqualTo("Today: R0.42 of your R5.00"));
            Assert.That(bar.QuerySelector(".use-meter-fill")!.GetAttribute("style"), Is.EqualTo("width: 8%"));
        });
    }

    [TestCase(null, 0)]
    [TestCase(1.5, 100)]
    public void AMeter_WithoutALimit_HasNoBar_AndOneOverItsLimit_IsFull(double? fraction, int filled)
    {
        using var ctx = new BunitContext();

        var meter = ctx.Render<UseMeter>(p => p.Add(m => m.Words, "Today: R0.42")
            .Add(m => m.Fraction, (decimal?)fraction));

        Assert.That(meter.FindAll(".use-meter-bar").Select(bar => bar.GetAttribute("aria-valuenow")),
            Is.EqualTo(fraction is null ? Array.Empty<string>() : [filled.ToString()]));
    }

    /// <summary>A visitor's day in words: what they spent, against their limit when there is one.</summary>
    [Test]
    public void AVisitorsDay_IsWorded_WithItsLimit_OrWithout()
    {
        var text = new TalkText();

        Assert.Multiple(() =>
        {
            Assert.That(text.TodaysUse("R0.42", "R5.00"), Is.EqualTo("You've used R0.42 of your R5.00 today"));
            Assert.That(text.TodaysUse("R0.42", null), Is.EqualTo("You've used R0.42 today"));
        });
    }
}
