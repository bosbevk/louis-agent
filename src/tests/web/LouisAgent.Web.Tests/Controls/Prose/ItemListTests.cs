using LouisAgent.Web.Controls.Prose;

namespace LouisAgent.Web.Tests.Controls.Prose;

/// <summary>A list in running text: its items, numbered when their order matters, bulleted when it doesn't.</summary>
public class ItemListTests
{
    [TestCase(false, "ul")]
    [TestCase(true, "ol")]
    public void AList_IsNumbered_OnlyWhenItsOrderMatters(bool numbered, string tag)
    {
        using var ctx = new BunitContext();

        var list = ctx.Render<ItemList>(p => p.Add(items => items.Numbered, numbered)
            .AddChildContent<ListItem>(item => item.AddChildContent("The death is reported.")));

        var root = list.Find($"{tag}.item-list");
        Assert.That(root.QuerySelectorAll("li").Select(item => item.TextContent),
            Is.EqualTo(new[] { "The death is reported." }));
    }
}
