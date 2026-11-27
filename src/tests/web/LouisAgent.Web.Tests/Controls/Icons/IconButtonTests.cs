using LouisAgent.Web.Controls.Icons;

namespace LouisAgent.Web.Tests.Controls.Icons;

/// <summary>
/// A small press that is only its icon says what it does in its title, and tells the page when pressed; one of first
/// letters shows each in its dot before its words.
/// </summary>
public class IconButtonTests
{
    [Test]
    public void TheButton_IsItsIcon_WithItsTitle_AndTellsThePage()
    {
        using var ctx = new BunitContext();
        int pressed = 0;

        var cut = ctx.Render<IconButton>(p => p
            .Add(button => button.Icon, "copy")
            .Add(button => button.Title, "Copy the answer")
            .Add(button => button.OnClick, () => pressed++));
        cut.Find("button").Click();

        Assert.Multiple(() =>
        {
            Assert.That(cut.Find("button.action").GetAttribute("title"), Is.EqualTo("Copy the answer"));
            Assert.That(cut.Find("button").GetAttribute("aria-label"), Is.EqualTo("Copy the answer"));
            Assert.That(cut.Find("button .ic").ClassList, Does.Contain("i-copy"));
            Assert.That(pressed, Is.EqualTo(1));
        });
    }

    [Test]
    public void AToolsPress_TakesTheToolbarsLook()
    {
        using var ctx = new BunitContext();

        var cut = ctx.Render<IconButton>(p => p
            .Add(button => button.Icon, "mic").Add(button => button.Title, "Voice").Add(button => button.Tool, true));

        Assert.That(cut.Find("button").ClassName, Is.EqualTo("tool-button"));
    }

    [Test]
    public void ASpacer_PushesWhatFollowsToTheEnd() =>
        Assert.That(new BunitContext().Render<LouisAgent.Web.Controls.Layout.Spacer>().Find("span").ClassName,
            Is.EqualTo("flex-grow-1"));

    [Test]
    public void AnIcon_IsTheThemesIcon_HiddenFromAScreenReader()
    {
        using var ctx = new BunitContext();

        var cut = ctx.Render<Icon>(p => p.Add(icon => icon.Name, "globe"));

        Assert.Multiple(() =>
        {
            Assert.That(cut.Find("span").ClassName, Is.EqualTo("ic i-globe"));
            Assert.That(cut.Find("span").GetAttribute("aria-hidden"), Is.EqualTo("true"));
        });
    }

    [Test]
    public void AnInitialsButton_ShowsEachInitial_ThenItsWords()
    {
        using var ctx = new BunitContext();
        IReadOnlyList<string> initials = ["W", "G"];

        var cut = ctx.Render<InitialsButton>(p => p
            .Add(button => button.Initials, initials)
            .Add(button => button.Text, "3 sources")
            .Add(button => button.Title, "Show the sources"));

        Assert.Multiple(() =>
        {
            Assert.That(cut.FindAll(".source-dot").Select(dot => dot.TextContent), Is.EqualTo(new[] { "W", "G" }));
            Assert.That(cut.Find("button").TextContent, Does.EndWith("3 sources"));
            Assert.That(cut.Find("button").GetAttribute("title"), Is.EqualTo("Show the sources"));
        });
    }
}
