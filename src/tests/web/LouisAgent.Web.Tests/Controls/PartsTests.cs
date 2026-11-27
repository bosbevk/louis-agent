using LouisAgent.Web.Controls.Actions;
using LouisAgent.Web.Controls.Figures;
using LouisAgent.Web.Controls.Layout;
using LouisAgent.Web.Controls.Text;
using Microsoft.AspNetCore.Components;

namespace LouisAgent.Web.Tests.Controls;

/// <summary>
/// The framework's smaller parts, each in the theme's look: figures side by side, a quiet line, a page's top with
/// its actions, a button that does something and a link drawn as one.
/// </summary>
public class PartsTests
{
    /// <summary>Text as content, for the parts that hold other parts.</summary>
    private static RenderFragment Words(string words) => builder => builder.AddContent(0, words);

    /// <summary>Figures stand side by side, each a big value over its small name.</summary>
    [Test]
    public void Figures_StandSideBySide_EachAValueOverItsName()
    {
        using var ctx = new BunitContext();
        RenderFragment two = builder =>
        {
            builder.OpenComponent<Figure>(0);
            builder.AddComponentParameter(1, nameof(Figure.Value), "3");
            builder.AddComponentParameter(2, nameof(Figure.Name), "budgets");
            builder.CloseComponent();
        };

        var figures = ctx.Render<Figures>(row => row.Add(f => f.ChildContent, two));

        Assert.Multiple(() =>
        {
            Assert.That(figures.Find(".figure-value").TextContent, Is.EqualTo("3"));
            Assert.That(figures.Find(".figure-name").TextContent, Is.EqualTo("budgets"));
        });
        Snapshots.Match("Controls/Figures.html", figures.Markup);
    }

    /// <summary>A quiet line is its words, said softly.</summary>
    [Test]
    public void AQuietLine_IsItsWordsSaidSoftly()
    {
        using var ctx = new BunitContext();

        var line = ctx.Render<QuietLine>(quiet => quiet.Add(q => q.Text, "Loading…"));

        Assert.That(line.Find(".muted").TextContent, Is.EqualTo("Loading…"));
    }

    /// <summary>A page's top shows its title, its line, and its actions.</summary>
    [Test]
    public void APageTop_ShowsItsTitleLineAndActions()
    {
        using var ctx = new BunitContext();

        var head = ctx.Render<PageTop>(page => page.Add(p => p.Title, "Budgets").Add(p => p.Lead, "Limits.")
            .Add(p => p.Actions, Words("Reload")));

        Assert.Multiple(() =>
        {
            Assert.That(head.Find(".page-head h1").TextContent, Is.EqualTo("Budgets"));
            Assert.That(head.Find(".page-head p").TextContent, Is.EqualTo("Limits."));
            Assert.That(head.Find(".page-actions").TextContent, Is.EqualTo("Reload"));
        });
        Snapshots.Match("Controls/PageTop.html", head.Markup);
    }

    /// <summary>A button says what it does, with its icon, and does it when pressed.</summary>
    [Test]
    public void AnActionButton_DoesItsThingWhenPressed()
    {
        using var ctx = new BunitContext();
        int pressed = 0;

        var button = ctx.Render<ActionButton>(action => action.Add(a => a.Text, "Reload").Add(a => a.Icon, "refresh")
            .Add(a => a.OnClick, () => pressed++));
        button.Find("button").Click();

        Assert.Multiple(() =>
        {
            Assert.That(button.Find("button").TextContent, Is.EqualTo("Reload"));
            Assert.That(button.Find(".ic").ClassList, Does.Contain("i-refresh"));
            Assert.That(pressed, Is.EqualTo(1));
        });
        Snapshots.Match("Controls/ActionButton.html", button.Markup);
    }

    /// <summary>A sidebar link has its icon and its words, and goes to its area's page.</summary>
    [Test]
    public void ASideLink_HasItsIconAndWords()
    {
        using var ctx = new BunitContext();

        var link = ctx.Render<SideLink>(side => side.Add(s => s.Text, "Budgets").Add(s => s.Href, "/admin/budgets")
            .Add(s => s.Icon, "coin"));

        Assert.Multiple(() =>
        {
            Assert.That(link.Find(".side-link").GetAttribute("href"), Is.EqualTo("/admin/budgets"));
            Assert.That(link.Find(".side-link").TextContent, Is.EqualTo("Budgets"));
            Assert.That(link.Find(".ic").ClassList, Does.Contain("i-coin"));
        });
    }

    /// <summary>A link drawn as a button goes where it says.</summary>
    [Test]
    public void AnActionLink_GoesWhereItSays()
    {
        using var ctx = new BunitContext();

        var link = ctx.Render<ActionLink>(action => action.Add(a => a.Text, "Add budget").Add(a => a.Href, "/new")
            .Add(a => a.Icon, "plus"));

        Assert.Multiple(() =>
        {
            Assert.That(link.Find("a").GetAttribute("href"), Is.EqualTo("/new"));
            Assert.That(link.Find("a").TextContent, Is.EqualTo("Add budget"));
        });
    }
}
