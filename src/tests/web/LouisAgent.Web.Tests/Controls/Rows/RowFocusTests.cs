using LouisAgent.Web.Controls.Rows;
using Microsoft.AspNetCore.Components;

namespace LouisAgent.Web.Tests.Controls.Rows;

/// <summary>A browser drops the focus of a button that is turned off, so a pressed row takes it back.</summary>
public class RowFocusTests
{
    /// <summary>Of two rows that were turned off, only the pressed one takes the focus once it is on again.</summary>
    [Test]
    public void ThePressedRow_TakesTheFocusBack_OnceItIsOnAgain()
    {
        using var ctx = new BunitContext();
        ctx.JSInterop.Mode = JSRuntimeMode.Loose;
        var pressed = ctx.Render<RowButton>(p => p.Add(x => x.Heading, "First"));
        var other = ctx.Render<RowButton>(p => p.Add(x => x.Heading, "Second"));
        // Read at the first draw, since a later one leaves the reference out of the markup.
        string? drawn = pressed.Find("button").GetAttribute("blazor:elementReference");

        pressed.Find("button").Click();
        pressed.Render(p => p.Add(x => x.Disabled, true));
        other.Render(p => p.Add(x => x.Disabled, true));
        pressed.Render(p => p.Add(x => x.Disabled, false));
        other.Render(p => p.Add(x => x.Disabled, false));

        var focused = (ElementReference)ctx.JSInterop.VerifyFocusAsyncInvoke().Arguments[0]!;
        Assert.That(focused.Id, Is.EqualTo(drawn));
    }

    /// <summary>A page can put the focus on a row, as after the row that was pressed is gone.</summary>
    [Test]
    public async Task APage_CanPutTheFocusOnARow()
    {
        using var ctx = new BunitContext();
        ctx.JSInterop.Mode = JSRuntimeMode.Loose;
        var row = ctx.Render<RowButton>(p => p.Add(x => x.Heading, "First"));

        await row.InvokeAsync(() => row.Instance.FocusAsync().AsTask());

        ctx.JSInterop.VerifyFocusAsyncInvoke().Arguments[0].ShouldBeElementReferenceTo(row.Find("button"));
    }

    /// <summary>The row the person is on now is tinted, and a screen reader hears that it is the current one.</summary>
    [Test]
    public void TheCurrentRow_IsMarked()
    {
        using var ctx = new BunitContext();

        var row = ctx.Render<RowButton>(p => p.Add(x => x.Heading, "First").Add(x => x.Current, true));

        var button = row.Find("button");
        Assert.Multiple(() =>
        {
            Assert.That(button.ClassList, Does.Contain("is-current"));
            // Bootstrap's see-through background would win over the tint.
            Assert.That(button.ClassList, Does.Not.Contain("bg-transparent"));
            Assert.That(button.GetAttribute("aria-current"), Is.EqualTo("true"));
        });
    }

    /// <summary>Rows in a list are a list to a screen reader too, which says how many there are.</summary>
    [Test]
    public void AListOfRows_IsAList_WithOneRowInEachItem()
    {
        using var ctx = new BunitContext();

        var list = ctx.Render<RowList<string>>(p => p
            .Add(x => x.Items, ["First", "Second"])
            .Add(x => x.ChildContent, name => $"<button class=\"row-link\">{name}</button>"));

        Assert.That(list.FindAll("ul.row-list > li > button.row-link").Select(button => button.TextContent),
            Is.EqualTo(new[] { "First", "Second" }));
    }
}
