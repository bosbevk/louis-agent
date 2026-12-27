using LouisAgent.Web.Components.Editing;
using LouisAgent.Web.Controls.Fields;

namespace LouisAgent.Web.Tests.Controls.Fields;

/// <summary>
/// F142: one labelled box of a form a person fills in: its label over it, a line or a box that grows, and what was
/// typed handed back when the person leaves it. A box left empty hands back nothing, so an optional field stays unset.
/// </summary>
public class TextFieldTests
{
    /// <summary>What the field last handed back, and whether it did.</summary>
    private sealed class Holder
    {
        /// <summary>The value as last changed.</summary>
        public string? Value { get; set; }

        /// <summary>How many times the field handed a value back.</summary>
        public int Times { get; set; }
    }

    /// <summary>The field over this value.</summary>
    private static IRenderedComponent<TextField> Render(BunitContext ctx, Holder holder, string? value,
        bool multiline = false) =>
        ctx.Render<TextField>(parameters => parameters
            .Add(field => field.Label, "Summary")
            .Add(field => field.Value, value)
            .Add(field => field.Multiline, multiline)
            .Add(field => field.Hint, "Two or three sentences.")
            .Add(field => field.ValueChanged, changed =>
            {
                holder.Value = changed;
                holder.Times++;
            }));

    /// <summary>The label names the box, the box holds the value, and the hint sits under it.</summary>
    [Test]
    public void TheField_IsALabelOverItsBox_WithItsHint()
    {
        using var ctx = new BunitContext();

        var field = Render(ctx, new Holder(), "Builds software.");

        Assert.Multiple(() =>
        {
            Assert.That(field.Find("label .field-label").TextContent, Is.EqualTo("Summary"));
            Assert.That(field.Find("label input.field-box").GetAttribute("value"), Is.EqualTo("Builds software."));
            Assert.That(field.Find(".field-hint").TextContent, Is.EqualTo("Two or three sentences."));
        });
    }

    /// <summary>A field of several lines is a box that holds them.</summary>
    /// <summary>
    /// A field can be read only, required, a number or an address, and say under it why it was refused.
    /// </summary>
    [Test]
    public void AField_CanBeReadOnly_Required_OfItsKind_AndRefused()
    {
        using var ctx = new BunitContext();

        var cut = ctx.Render<TextField>(p => p
            .Add(field => field.Label, "Price").Add(field => field.Kind, TextKind.Number)
            .Add(field => field.ReadOnly, true).Add(field => field.Required, true)
            .Add(field => field.Error, "Too high"));

        var box = cut.Find("input");
        Assert.Multiple(() =>
        {
            Assert.That(box.GetAttribute("type"), Is.EqualTo("number"));
            Assert.That(box.HasAttribute("readonly"), Is.True);
            Assert.That(box.HasAttribute("required"), Is.True);
            Assert.That(cut.Find(".field-error").TextContent, Is.EqualTo("Too high"));
        });
    }

    /// <summary>A short note's box takes no more than its limit.</summary>
    [Test]
    public void AField_TakesNoMoreThanItsLimit()
    {
        using var ctx = new BunitContext();

        var cut = ctx.Render<TextField>(p => p.Add(field => field.Label, "Note").Add(field => field.MaxLength, 200));

        Assert.That(cut.Find("input").GetAttribute("maxlength"), Is.EqualTo("200"));
    }

    /// <summary>Leaving the box tells the page once, with what it holds, tidied; typing alone doesn't.</summary>
    [Test]
    public void LeavingTheBox_TellsThePage_WhatItHolds()
    {
        using var ctx = new BunitContext();
        var left = new List<string?>();

        var cut = ctx.Render<TextField>(p => p
            .Add(field => field.Label, "Location")
            .Add(field => field.OnLeft, text => left.Add(text)));
        cut.Find("input").Input("Durban ");
        cut.Find("input").Change(" Durban ");

        Assert.That(left, Is.EqualTo(new[] { "Durban" }));
    }

    [Test]
    public void AMultilineField_IsATextArea()
    {
        using var ctx = new BunitContext();

        var field = Render(ctx, new Holder(), "Line one.", multiline: true);

        Assert.That(field.Find("label textarea.field-box").GetAttribute("value"), Is.EqualTo("Line one."));
    }

    /// <summary>What is typed is handed back, trimmed, when the person leaves the box.</summary>
    [Test]
    public void WhatIsTyped_IsHandedBack_Trimmed()
    {
        using var ctx = new BunitContext();
        var holder = new Holder();
        var field = Render(ctx, holder, "Old");

        field.Find("input").Change("  New words ");

        Assert.That(holder.Value, Is.EqualTo("New words"));
    }

    /// <summary>
    /// Each keystroke is handed back as typed, so a preview beside the form keeps up, and the space between two
    /// words isn't taken away while the second is still to come.
    /// </summary>
    [Test]
    public void AKeystroke_IsHandedBack_AsTyped()
    {
        using var ctx = new BunitContext();
        var holder = new Holder();
        var field = Render(ctx, holder, "Old");

        field.Find("input").Input("New ");

        Assert.That(holder.Value, Is.EqualTo("New "));
    }

    /// <summary>A box left empty hands back nothing at all, not an empty word.</summary>
    [Test]
    public void AnEmptiedBox_HandsBackNothing()
    {
        using var ctx = new BunitContext();
        var holder = new Holder { Value = "Old" };
        var field = Render(ctx, holder, "Old");

        field.Find("input").Change("   ");

        Assert.Multiple(() =>
        {
            Assert.That(holder.Value, Is.Null);
            Assert.That(holder.Times, Is.EqualTo(1));
        });
    }

    /// <summary>A page can put the cursor in the box, a line or several.</summary>
    [TestCase(false, "input")]
    [TestCase(true, "textarea")]
    public async Task TheBox_CanBeGivenTheCursor(bool multiline, string element)
    {
        using var ctx = new BunitContext();
        ctx.JSInterop.Mode = JSRuntimeMode.Loose;
        var field = Render(ctx, new Holder(), "", multiline);

        await field.InvokeAsync(async () => await field.Instance.FocusAsync());

        ctx.JSInterop.VerifyFocusAsyncInvoke().Arguments[0].ShouldBeElementReferenceTo(field.Find(element));
    }
}
