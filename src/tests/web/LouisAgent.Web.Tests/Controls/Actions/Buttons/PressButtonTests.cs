using LouisAgent.Web.Controls.Actions;
using LouisAgent.Web.Controls.Actions.Buttons;
using Microsoft.AspNetCore.Components;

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

    /// <summary>A button that is off says so, and a press that reaches it does nothing.</summary>
    [Test]
    public void ADisabledButton_DoesNothing()
    {
        using var ctx = new BunitContext();
        int presses = 0;

        var button = ctx.Render<PressButton>(p => p.Add(b => b.Text, "Try again").Add(b => b.Disabled, true)
            .Add(b => b.OnClick, () => presses++)).Find("button");
        button.Click();

        Assert.Multiple(() =>
        {
            Assert.That(button.HasAttribute("disabled"), Is.True);
            Assert.That(presses, Is.Zero);
        });
    }

    /// <summary>A browser drops the focus of a button that is turned off, so a pressed one takes it back.</summary>
    [Test]
    public void APressedButton_TakesTheFocusBack_OnceItIsOnAgain()
    {
        using var ctx = new BunitContext();
        ctx.JSInterop.Mode = JSRuntimeMode.Loose;
        var button = ctx.Render<PressButton>(p => p.Add(b => b.Text, "Try again"));
        // Read at the first draw, since a later one leaves the reference out of the markup.
        string? drawn = button.Find("button").GetAttribute("blazor:elementReference");

        button.Find("button").Click();
        button.Render(p => p.Add(b => b.Disabled, true));
        button.Render(p => p.Add(b => b.Disabled, false));

        var focused = (ElementReference)ctx.JSInterop.VerifyFocusAsyncInvoke().Arguments[0]!;
        Assert.That(focused.Id, Is.EqualTo(drawn));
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
