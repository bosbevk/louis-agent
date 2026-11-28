using LouisAgent.Web.Controls.Actions;
using LouisAgent.Web.Controls.Actions.Buttons;

namespace LouisAgent.Web.Tests.Controls.Actions.Buttons;

/// <summary>
/// A button drawn as one of the theme's buttons, as a link button is, for a press that stays on the page, such as
/// Save as PDF: its kind by the same class, its words, its part's name, and the press it reports.
/// </summary>
public class PressButtonTests
{
    /// <summary>Each kind is drawn by the class a link of that kind wears.</summary>
    [TestCase(ButtonKind.Main, "btn-fill")]
    [TestCase(ButtonKind.Quiet, "btn-line")]
    public void AKind_IsDrawnByItsClass(ButtonKind kind, string drawn)
    {
        using var ctx = new BunitContext();

        var button = ctx.Render<PressButton>(p => p.Add(b => b.Text, "Save as PDF").Add(b => b.Kind, kind))
            .Find("button");

        Assert.That(button.ClassList, Is.EquivalentTo(new[] { "btn", drawn }));
    }

    /// <summary>The button says what it does, is named by its part, and reports a press.</summary>
    [Test]
    public void AButton_SaysWhatItDoes_AndReportsAPress()
    {
        using var ctx = new BunitContext();
        bool pressed = false;

        var button = ctx.Render<PressButton>(p => p.Add(b => b.Text, "Save as PDF").Add(b => b.Part, "cv-print")
            .Add(b => b.OnClick, () => pressed = true)).Find("button[data-part=cv-print]");
        button.Click();

        Assert.Multiple(() =>
        {
            Assert.That(button.TextContent, Is.EqualTo("Save as PDF"));
            Assert.That(button.GetAttribute("type"), Is.EqualTo("button"));
            Assert.That(pressed, Is.True);
        });
    }
}
