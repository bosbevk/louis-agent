using LouisAgent.Web.Controls.Site.Slides;
using LouisAgent.Web.Controls.Widget;
using LouisAgent.Web.Controls.Widget.Layouts;

namespace LouisAgent.Web.Tests.Controls.Widget.Layouts;

/// <summary>What the chat widget adds for each way it stands (F185.2 step 2), asked of the type (ADR 0123).</summary>
public class WidgetLookTests
{
    /// <summary>In place, the panel is always open, whatever the shared guide says.</summary>
    [Test]
    public void OnlyInPlace_IsAlwaysOpen()
    {
        Assert.Multiple(() =>
        {
            Assert.That(WidgetLook.IsAlwaysOpen(WidgetLayout.InPlace), Is.True);
            Assert.That(WidgetLook.IsAlwaysOpen(WidgetLayout.Corner), Is.False);
            Assert.That(WidgetLook.IsAlwaysOpen(WidgetLayout.Bar), Is.False);
            Assert.That(WidgetLook.IsAlwaysOpen(WidgetLayout.Docked), Is.False);
        });
    }

    /// <summary>In place there is no minimise, maximise or close; the others keep what they had.</summary>
    [Test]
    public void InPlace_HasNoWindowButtonsAndNoClose()
    {
        Assert.Multiple(() =>
        {
            Assert.That(WidgetLook.HasWindowButtons(WidgetLayout.InPlace), Is.False);
            Assert.That(WidgetLook.HasCloseButton(WidgetLayout.InPlace), Is.False);
            Assert.That(WidgetLook.HasWindowButtons(WidgetLayout.Corner), Is.True);
            Assert.That(WidgetLook.HasCloseButton(WidgetLayout.Corner), Is.True);
            Assert.That(WidgetLook.HasCloseButton(WidgetLayout.Docked), Is.True);
        });
    }

    /// <summary>In place, the widget and its panel wear the in-place class, and it is on a slides page as anywhere.</summary>
    [Test]
    public void InPlace_WearsItsClasses_OnEveryPage()
    {
        Assert.Multiple(() =>
        {
            Assert.That(WidgetLook.StateOf(WidgetLayout.InPlace, open: false), Is.EqualTo("is-in-place is-open"));
            Assert.That(WidgetLook.PanelOf(WidgetLayout.InPlace, ChatWindowSize.Minimised), Is.EqualTo("is-in-place"));
            Assert.That(WidgetLook.On(WidgetLayout.InPlace, PageLayout.Slides), Is.EqualTo(WidgetLayout.InPlace));
        });
    }
}
