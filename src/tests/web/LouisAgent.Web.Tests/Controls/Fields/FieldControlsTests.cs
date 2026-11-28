using LouisAgent.Web.Controls.Fields;

namespace LouisAgent.Web.Tests.Controls.Fields;

/// <summary>
/// The framework's fields: a text box of each kind the browser treats as it should, a number read by Blazor's own
/// input, a choice among an enum's members in their words, and a tick; each labelled, in the theme's field look.
/// </summary>
public class FieldControlsTests
{
    /// <summary>How the choice's members are said in the test.</summary>
    private enum Size
    {
        Small,
        Large
    }

    /// <summary>Each kind gives the box its type, what the browser may fill it with, and a phone's keyboard.</summary>
    [TestCase(TextKind.Text, "text", "off", null)]
    [TestCase(TextKind.Email, "email", "email", "email")]
    [TestCase(TextKind.Password, "password", "current-password", null)]
    [TestCase(TextKind.OneTimeCode, "text", "one-time-code", "numeric")]
    [TestCase(TextKind.Search, "search", "off", null)]
    public void ATextFieldsKind_SaysHowTheBrowserTreatsIt(TextKind kind, string type, string fill, string? keyboard)
    {
        using var ctx = new BunitContext();

        var box = ctx.Render<TextField>(field => field.Add(f => f.Label, "Email").Add(f => f.Kind, kind)).Find("input");

        Assert.Multiple(() =>
        {
            Assert.That(box.GetAttribute("type"), Is.EqualTo(type));
            Assert.That(box.GetAttribute("autocomplete"), Is.EqualTo(fill));
            Assert.That(box.GetAttribute("inputmode"), Is.EqualTo(keyboard));
        });
    }

    /// <summary>A number field is labelled, and a number typed is handed back as one.</summary>
    [Test]
    public void ANumberField_HandsBackTheNumberTyped()
    {
        using var ctx = new BunitContext();
        decimal? kept = null;

        var field = ctx.Render<NumberField>(number => number.Add(f => f.Label, "Limit, in US dollars")
            .Add(f => f.Step, "0.01").Add(f => f.ValueChanged, (decimal? typed) => kept = typed));
        field.Find("input").Change("20.5");

        Assert.Multiple(() =>
        {
            Assert.That(field.Find(".field-label").TextContent, Is.EqualTo("Limit, in US dollars"));
            Assert.That(field.Find("input").GetAttribute("type"), Is.EqualTo("number"));
            Assert.That(kept, Is.EqualTo(20.5m));
        });
        Snapshots.Match("Controls/NumberField.html", field.Markup);
    }

    /// <summary>A choice offers every member in its words, and hands back the one chosen.</summary>
    [Test]
    public void AChoiceField_OffersEveryMemberInItsWords_AndHandsBackTheOneChosen()
    {
        using var ctx = new BunitContext();
        Size kept = Size.Small;

        var field = ctx.Render<ChoiceField<Size>>(choice => choice.Add(f => f.Label, "Size")
            .Add(f => f.Words, size => size == Size.Small ? "small" : "large")
            .Add(f => f.ValueChanged, (Size chosen) => kept = chosen));
        field.Find("select").Change("Large");

        Assert.Multiple(() =>
        {
            Assert.That(field.FindAll("option").Select(option => option.TextContent),
                Is.EqualTo(new[] { "small", "large" }));
            Assert.That(kept, Is.EqualTo(Size.Large));
        });
        Snapshots.Match("Controls/ChoiceField.html", field.Markup);
    }

    /// <summary>
    /// A choice among values no enum holds offers the ones it is given, and says on a hover what they mean.
    /// </summary>
    [Test]
    public void AChoiceField_OffersTheValuesItIsGiven()
    {
        using var ctx = new BunitContext();
        string kept = "ZAR";

        var field = ctx.Render<ChoiceField<string>>(choice => choice.Add(f => f.Label, "Currency")
            .Add(f => f.Value, "ZAR").Add(f => f.Choices, ["ZAR", "USD"])
            .Add(f => f.Words, code => code == "USD" ? "USD ($)" : code)
            .Add(f => f.Title, "As charged")
            .Add(f => f.ValueChanged, (string chosen) => kept = chosen));
        field.Find("select").Change("USD");

        Assert.Multiple(() =>
        {
            Assert.That(field.FindAll("option").Select(option => option.TextContent),
                Is.EqualTo(new[] { "ZAR", "USD ($)" }));
            Assert.That(field.Find("label").GetAttribute("title"), Is.EqualTo("As charged"));
            Assert.That(kept, Is.EqualTo("USD"));
        });
    }

    /// <summary>A tick says what it means beside its box, and hands back whether it is ticked.</summary>
    [Test]
    public void ACheckField_HandsBackTheTick()
    {
        using var ctx = new BunitContext();
        bool kept = false;

        var field = ctx.Render<CheckField>(check => check.Add(f => f.Label, "Reduce motion")
            .Add(f => f.ValueChanged, (bool ticked) => kept = ticked));
        field.Find("input").Change(true);

        Assert.Multiple(() =>
        {
            Assert.That(field.Find("label").TextContent.Trim(), Is.EqualTo("Reduce motion"));
            Assert.That(kept, Is.True);
        });
        Snapshots.Match("Controls/CheckField.html", field.Markup);
    }
}
