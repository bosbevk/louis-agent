using LouisAgent.Web.Controls.Actions;
using LouisAgent.Web.Controls.Inputs;

namespace LouisAgent.Web.Tests.Controls.Inputs;

/// <summary>
/// One cell of a row a person fills in: a bare box that names itself to a screen reader and in its empty face, and
/// hands back what it holds when the person leaves it; and a press that says on a hover what it does.
/// </summary>
public class CellBoxTests
{
    [Test]
    public void TheBox_NamesItself_AndHandsBackWhatItHolds()
    {
        using var ctx = new BunitContext();
        string? held = null;

        var cut = ctx.Render<CellBox>(p => p
            .Add(box => box.Label, "Name").Add(box => box.Value, "Bread")
            .Add(box => box.ValueChanged, text => held = text));
        cut.Find("input").Change("Milk");

        Assert.Multiple(() =>
        {
            Assert.That(cut.Find("input").GetAttribute("aria-label"), Is.EqualTo("Name"));
            Assert.That(cut.Find("input").GetAttribute("placeholder"), Is.EqualTo("Name"));
            Assert.That(cut.Find("input").ClassList, Does.Contain("field-box"));
            Assert.That(held, Is.EqualTo("Milk"));
        });
    }

    [Test]
    public void APress_SaysWhatItDoes_OnAHover()
    {
        using var ctx = new BunitContext();

        var cut =
            ctx.Render<ActionButton>(p => p.Add(button => button.Text, "↑").Add(button => button.Title, "Move up"));

        Assert.Multiple(() =>
        {
            Assert.That(cut.Find("button").GetAttribute("title"), Is.EqualTo("Move up"));
            Assert.That(cut.Find("button").GetAttribute("aria-label"), Is.EqualTo("Move up"));
        });
    }
}
