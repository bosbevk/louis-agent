using LouisAgent.Web.Components.Areas.Themes;

namespace LouisAgent.Web.Tests.Rules.Sites.FirstPaint;

/// <summary>
/// The first paint, run as it ships against a page whose clock is held still. It says what a visitor sees before
/// anything is drawn: what they picked, and otherwise what the page's file wrote.
/// </summary>
public class FirstPaintClockTests
{
    /// <summary>A morning, as any test that doesn't care about the hour holds the clock.</summary>
    private static readonly DateTimeOffset Morning = new(2026, 11, 30, 10, 0, 0, TimeSpan.Zero);

    /// <summary>What louis-agent.dev's file writes on its <c>&lt;html&gt;</c> today.</summary>
    private static readonly Dictionary<string, string> GlassInTheLight = new()
    {
        [SiteLook.ThemeAttribute] = "glass",
        [SiteLook.StyleAttribute] = "light",
    };

    /// <summary>A browser that remembers nothing.</summary>
    private static readonly Dictionary<string, string> NothingRemembered = [];

    /// <summary>A page whose file writes the light style and asks for its style by the visitor's clock.</summary>
    private static readonly Dictionary<string, string> LightByTheClock = new()
    {
        [SiteLook.ThemeAttribute] = "after-hours",
        [SiteLook.StyleAttribute] = "light",
        [SiteLook.StyleByAttribute] = SiteLook.ByClock,
    };

    /// <summary>
    /// A page that follows the clock opens dark in the evening and light by day, the first minute of each hour
    /// that turns it and the last minute before it included.
    /// </summary>
    [TestCase(20, 0, "dark")]
    [TestCase(10, 0, "light")]
    [TestCase(SiteLook.NightFromHour, 0, "dark")]
    [TestCase(SiteLook.NightFromHour - 1, 59, "light")]
    [TestCase(SiteLook.DayFromHour, 0, "light")]
    [TestCase(SiteLook.DayFromHour - 1, 59, "dark")]
    [TestCase(0, 0, "dark")]
    public void APageByTheClock_OpensInTheStyleOfTheHour(int hour, int minute, string style)
    {
        var page = new FirstPaintPage(LightByTheClock, NothingRemembered, At(hour, minute));

        page.Paint();

        Assert.That(page.Attribute(SiteLook.StyleAttribute), Is.EqualTo(style));
    }

    /// <summary>A style the visitor picked wins over the clock, at night and by day.</summary>
    [TestCase("light", 20)]
    [TestCase("dark", 10)]
    public void APickedStyle_WinsOverTheClock(string picked, int hour)
    {
        var remembered = new Dictionary<string, string> { [SiteLook.StyleKey] = picked };
        var page = new FirstPaintPage(LightByTheClock, remembered, At(hour, 0));

        page.Paint();

        Assert.That(page.Attribute(SiteLook.StyleAttribute), Is.EqualTo(picked));
    }

    /// <summary>A page that doesn't ask for the clock stays as its file wrote it, at night too.</summary>
    [Test]
    public void APageNotByTheClock_StaysLightAtNight()
    {
        var page = new FirstPaintPage(GlassInTheLight, NothingRemembered, At(20, 0));

        page.Paint();

        Assert.That(page.Attribute(SiteLook.StyleAttribute), Is.EqualTo("light"));
    }

    /// <summary>The clock's answer is never kept, so it never becomes a pick the visitor didn't make.</summary>
    [Test]
    public void TheClock_KeepsNothing()
    {
        var page = new FirstPaintPage(LightByTheClock, NothingRemembered, At(20, 0));

        page.Paint();

        Assert.Multiple(() =>
        {
            Assert.That(page.Attribute(SiteLook.StyleAttribute), Is.EqualTo("dark"));
            Assert.That(page.Kept, Is.Empty);
        });
    }

    /// <summary>That hour and minute on the visitor's clock, on a day in late November.</summary>
    private static DateTimeOffset At(int hour, int minute) => new(2026, 11, 30, hour, minute, 0, TimeSpan.Zero);

    /// <summary>A visitor who picked dark sees dark before anything is drawn.</summary>
    [Test]
    public void APickedStyle_IsOnBeforeThePaint()
    {
        var pickedDark = new Dictionary<string, string> { [SiteLook.StyleKey] = "dark" };
        var page = new FirstPaintPage(GlassInTheLight, pickedDark, Morning);

        page.Paint();

        Assert.That(page.Attribute(SiteLook.StyleAttribute), Is.EqualTo("dark"));
    }

    /// <summary>With nothing remembered, the page keeps the look its file wrote.</summary>
    [Test]
    public void NothingRemembered_KeepsWhatTheFileWrote()
    {
        var page = new FirstPaintPage(GlassInTheLight, NothingRemembered, Morning);

        page.Paint();

        Assert.Multiple(() =>
        {
            Assert.That(page.Attribute(SiteLook.ThemeAttribute), Is.EqualTo("glass"));
            Assert.That(page.Attribute(SiteLook.StyleAttribute), Is.EqualTo("light"));
        });
    }
}
