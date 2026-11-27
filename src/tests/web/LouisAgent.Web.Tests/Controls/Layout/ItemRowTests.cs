using LouisAgent.Web.Controls.Inputs;
using LouisAgent.Web.Controls.Layout;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;

namespace LouisAgent.Web.Tests.Controls.Layout;

/// <summary>
/// A list's row in a sidebar, its link and its actions beside it, marked while it is open; and the box its name is
/// changed in, in place, which hands back each keystroke, each key and leaving.
/// </summary>
public class ItemRowTests
{
    /// <summary>Text as content, for the row's actions.</summary>
    private static RenderFragment Words(string words) => builder => builder.AddContent(0, words);

    [Test]
    public void ARow_IsItsLink_AndItsActions_MarkedWhileOpen()
    {
        using var ctx = new BunitContext();

        var cut = ctx.Render<ItemRow>(p => p
            .Add(row => row.Href, "chat/1").Add(row => row.Text, "Prices").Add(row => row.Active, true)
            .Add(row => row.Actions, Words("menu")));

        Assert.Multiple(() =>
        {
            Assert.That(cut.Find(".item-row").ClassList, Does.Contain("active"));
            Assert.That(cut.Find(".item-row > a").GetAttribute("href"), Is.EqualTo("chat/1"));
            Assert.That(cut.Find(".item-row > a").GetAttribute("title"), Is.EqualTo("Prices"));
            Assert.That(cut.Find(".item-row").TextContent, Does.Contain("menu"));
        });
    }

    [Test]
    public void TheRenameBox_HandsBackEachKeystroke_EachKey_AndLeaving()
    {
        using var ctx = new BunitContext();
        var typed = new List<string>();
        var keys = new List<string>();
        int left = 0;

        var cut = ctx.Render<RenameBox>(p => p
            .Add(box => box.Id, "rename-input").Add(box => box.Label, "New name").Add(box => box.Value, "Old")
            .Add(box => box.ValueChanged, text => typed.Add(text))
            .Add(box => box.OnKeyDown, (KeyboardEventArgs key) => keys.Add(key.Key))
            .Add(box => box.OnLeave, () => left++));
        var input = cut.Find("input#rename-input");
        input.Input("New");
        input.KeyDown(Key.Enter);
        input.Blur();

        Assert.Multiple(() =>
        {
            Assert.That(input.GetAttribute("aria-label"), Is.EqualTo("New name"));
            Assert.That(typed, Is.EqualTo(new[] { "New" }));
            Assert.That(keys, Is.EqualTo(new[] { "Enter" }));
            Assert.That(left, Is.EqualTo(1));
        });
    }
}
