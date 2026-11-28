using LouisAgent.Web.Controls.Dropdowns;
using LouisAgent.Web.Controls.Dropdowns.Items;
using Microsoft.AspNetCore.Components;

namespace LouisAgent.Web.Tests.Controls.Dropdowns;

/// <summary>
/// A menu that drops from its button, as Bootstrap's dropdown draws it: the button that opens it in its kind's look,
/// and the menu's parts in the order given: presses and links with their icons, headings, dividers and lines of text.
/// </summary>
public class DropdownTests
{
    /// <summary>Text as content, for the toggle's inside.</summary>
    private static RenderFragment Words(string words) => builder => builder.AddContent(0, words);

    [Test]
    public void TheToggle_OpensTheMenu_InItsKindsLook()
    {
        using var ctx = new BunitContext();

        var cut = ctx.Render<Dropdown>(p => p
            .Add(menu => menu.Kind, ToggleKind.Avatar)
            .Add(menu => menu.Label, "Profile")
            .Add(menu => menu.End, true)
            .Add(menu => menu.Toggle, Words("L")));

        var toggle = cut.Find(".dropdown > button");
        Assert.Multiple(() =>
        {
            Assert.That(toggle.GetAttribute("data-bs-toggle"), Is.EqualTo("dropdown"));
            Assert.That(toggle.GetAttribute("aria-expanded"), Is.EqualTo("false"));
            Assert.That(toggle.GetAttribute("aria-label"), Is.EqualTo("Profile"));
            Assert.That(toggle.ClassName, Is.EqualTo("profile-button"));
            Assert.That(toggle.TextContent, Is.EqualTo("L"));
            Assert.That(cut.Find(".dropdown-menu").ClassName,
                Is.EqualTo("dropdown-menu dropdown-menu-end profile-menu"));
        });
    }

    [Test]
    public void AToolsMenu_OpensUpwards_FromItsToolButton()
    {
        using var ctx = new BunitContext();

        var cut = ctx.Render<Dropdown>(p => p
            .Add(menu => menu.Kind, ToggleKind.ToolWords).Add(menu => menu.Up, true)
            .Add(menu => menu.Toggle, Words("Tools")));

        Assert.Multiple(() =>
        {
            Assert.That(cut.Find("div").ClassName, Is.EqualTo("dropdown dropup"));
            Assert.That(cut.Find("button").ClassName, Is.EqualTo("tool-button tool-button-label"));
        });
    }

    [Test]
    public void AFileItem_PicksFiles_WithItsIconAndWords()
    {
        using var ctx = new BunitContext();

        var cut = ctx.Render<MenuFile>(p => p.Add(item => item.Icon, "file").Add(item => item.Text, "Upload a file"));

        Assert.Multiple(() =>
        {
            Assert.That(cut.Find("li > label.dropdown-item.file-item").TextContent, Does.Contain("Upload a file"));
            Assert.That(cut.Find("label input[type=file]").HasAttribute("multiple"), Is.True);
            Assert.That(cut.Find("label .ic").ClassList, Does.Contain("i-file"));
        });
    }

    [Test]
    public void AnItem_IsAPressOrALink_WithItsIcon_ItsTick_AndItsDanger()
    {
        using var ctx = new BunitContext();
        int pressed = 0;

        var press = ctx.Render<MenuItem>(p => p
            .Add(item => item.Icon, "trash").Add(item => item.Text, "Delete")
            .Add(item => item.Danger, true).Add(item => item.OnClick, () => pressed++));
        var link = ctx.Render<MenuItem>(p => p.Add(item => item.Text, "Admin").Add(item => item.Href, "admin"));
        var chosen = ctx.Render<MenuItem>(p => p.Add(item => item.Text, "English").Add(item => item.Active, true));
        press.Find("button").Click();

        Assert.Multiple(() =>
        {
            Assert.That(press.Find("li > button.dropdown-item.danger .ic").ClassList, Does.Contain("i-trash"));
            Assert.That(pressed, Is.EqualTo(1));
            Assert.That(link.Find("li > a.dropdown-item").GetAttribute("href"), Is.EqualTo("admin"));
            Assert.That(chosen.Find(".dropdown-item").ClassList, Does.Contain("active"));
            Assert.That(chosen.Find(".dropdown-item").GetAttribute("aria-current"), Is.EqualTo("true"));
            Assert.That(chosen.FindAll(".i-check"), Has.Count.EqualTo(1), "the chosen one carries a tick");
        });
    }

    [Test]
    public void TheMenusOtherParts_AreHeadingsDividersAndLines()
    {
        using var ctx = new BunitContext();

        var header = ctx.Render<MenuHeader>(p => p.Add(part => part.Text, "Language"));
        var divider = ctx.Render<MenuDivider>();
        var line = ctx.Render<MenuText>(p => p
            .Add(part => part.Text, "This chat").Add(part => part.Value, "R0.12").Add(part => part.Note, "2 chats"));

        Assert.Multiple(() =>
        {
            Assert.That(header.Find("li > h6.dropdown-header").TextContent, Is.EqualTo("Language"));
            Assert.That(divider.FindAll("li > hr.dropdown-divider"), Has.Count.EqualTo(1));
            Assert.That(line.Find(".menu-text").TextContent, Does.Contain("This chat").And.Contain("2 chats"));
            Assert.That(line.Find(".menu-text strong").TextContent, Is.EqualTo("R0.12"));
        });
    }
}
