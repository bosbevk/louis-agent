using LouisAgent.Web.Controls.Fields;

namespace LouisAgent.Web.Tests.Controls.Fields;

/// <summary>
/// The password field hides what's typed until asked, says so in the caller's words, and hands every keystroke to
/// the form.
/// </summary>
public class PasswordFieldTests
{
    [Test]
    public void TheButton_ShowsAndHidesThePassword()
    {
        using var ctx = new BunitContext();
        var cut = ctx.Render<PasswordField>(p => p.Add(f => f.Label, "Password"));

        Assert.That(cut.Find("input").GetAttribute("type"), Is.EqualTo("password"));
        cut.Find("button").Click();
        Assert.Multiple(() =>
        {
            Assert.That(cut.Find("input").GetAttribute("type"), Is.EqualTo("text"));
            Assert.That(cut.Find("button").GetAttribute("aria-label"), Is.EqualTo("Hide the password"));
        });
    }

    [Test]
    public void TheButtonsWords_AreTheCallers()
    {
        using var ctx = new BunitContext();
        var cut = ctx.Render<PasswordField>(p => p
            .Add(f => f.Label, "Wagwoord")
            .Add(f => f.ShowText, "Wys")
            .Add(f => f.HideText, "Steek weg"));

        Assert.That(cut.Find("button").GetAttribute("aria-label"), Is.EqualTo("Wys"));
        cut.Find("button").Click();
        Assert.That(cut.Find("button").GetAttribute("aria-label"), Is.EqualTo("Steek weg"));
    }

    [Test]
    public void WhatIsTyped_ReachesTheForm()
    {
        using var ctx = new BunitContext();
        string? value = "";
        var cut = ctx.Render<PasswordField>(p =>
            p.Add(f => f.Label, "Password").Add(f => f.ValueChanged, typed => value = typed));

        cut.Find("input").Input("secret");

        Assert.That(value, Is.EqualTo("secret"));
    }

    [Test]
    public void TheField_IsDrawnAsEveryFieldIs()
    {
        using var ctx = new BunitContext();
        var cut = ctx.Render<PasswordField>(p => p.Add(f => f.Label, "Password").Add(f => f.Hint, "Eight or more"));

        Assert.Multiple(() =>
        {
            Assert.That(cut.Find(".field .field-label").TextContent, Is.EqualTo("Password"));
            Assert.That(cut.Find("input").ClassList, Does.Contain("field-box"));
            Assert.That(cut.Find(".field-hint").TextContent, Is.EqualTo("Eight or more"));
        });
    }
}
