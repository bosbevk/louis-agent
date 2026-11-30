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
