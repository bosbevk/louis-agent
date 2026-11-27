using LouisAgent.Web.Controls.Actions.Asking;

namespace LouisAgent.Web.Tests.Controls.Actions;

/// <summary>
/// A press that asks first where it has a question: its question with a yes and a no, the yes doing it and the no
/// going back; with no question it does it at once.
/// </summary>
public class ConfirmButtonTests
{
    [Test]
    public void WithNoQuestion_ItDoesItAtOnce()
    {
        using var ctx = new BunitContext();
        int done = 0;

        var cut = ctx.Render<ConfirmButton>(p => p
            .Add(press => press.Text, "Refresh").Add(press => press.OnConfirmed, () => done++));
        cut.Find(".confirm-button").Click();

        Assert.That(done, Is.EqualTo(1));
    }

    [Test]
    public void WithAQuestion_ItAsksFirst_AndTheYesDoesIt()
    {
        using var ctx = new BunitContext();
        int done = 0;

        var cut = ctx.Render<ConfirmButton>(p => p
            .Add(press => press.Text, "Delete").Add(press => press.Question, "Delete it for good?")
            .Add(press => press.OnConfirmed, () => done++));
        cut.Find(".confirm-button").Click();

        Assert.Multiple(() =>
        {
            Assert.That(done, Is.EqualTo(0), "asked, not yet done");
            Assert.That(cut.Find(".confirm-ask").TextContent, Does.StartWith("Delete it for good?"));
            Assert.That(cut.Find(".confirm-yes").TextContent, Is.EqualTo("Yes, delete"));
        });
        cut.Find(".confirm-yes").Click();
        Assert.That(done, Is.EqualTo(1));
    }

    [Test]
    public void TheNo_GoesBack_WithoutDoingIt()
    {
        using var ctx = new BunitContext();
        int done = 0;

        var cut = ctx.Render<ConfirmButton>(p => p
            .Add(press => press.Text, "Delete").Add(press => press.Question, "Sure?")
            .Add(press => press.OnConfirmed, () => done++));
        cut.Find(".confirm-button").Click();
        cut.Find(".confirm-no").Click();

        Assert.Multiple(() =>
        {
            Assert.That(done, Is.EqualTo(0));
            Assert.That(cut.FindAll(".confirm-ask"), Is.Empty);
            Assert.That(cut.FindAll(".confirm-button"), Has.Count.EqualTo(1));
        });
    }
}
