using LouisAgent.Web.Controls.Compose;

namespace LouisAgent.Web.Tests.Controls.Compose;

/// <summary>
/// A chat in a column: its conversation, a line over the message box when it has one, and the box; and a question
/// to tap, its lead before it, which asks it.
/// </summary>
public class ChatColumnTests
{
    [Test]
    public void AColumn_HoldsItsConversation_ItsLineOverTheBox_AndTheBox()
    {
        using var ctx = new BunitContext();

        var column = ctx.Render<ChatColumn>(p => p
            .Add(chat => chat.Class, "live-chat").Add(chat => chat.Aside, "<button>back</button>")
            .Add(chat => chat.MessageBox, "<textarea></textarea>").AddChildContent("<div class=\"messages\"></div>"));
        var plain = ctx.Render<ChatColumn>(p => p.Add(chat => chat.MessageBox, "<textarea></textarea>"));

        var root = column.Find("div.chat-column");
        Assert.Multiple(() =>
        {
            Assert.That(root.ClassList, Does.Contain("live-chat"));
            Assert.That(root.Children.Select(child => child.ClassName),
                Is.EqualTo(new[] { "messages", "chat-column-aside", "chat-column-composer" }));
            Assert.That(root.QuerySelector(".chat-column-composer textarea"), Is.Not.Null);
            Assert.That(plain.FindAll(".chat-column-aside"), Is.Empty);
        });
    }

    [Test]
    public void AQuestionToTap_ShowsItsLeadAndWords_AndAsksIt()
    {
        using var ctx = new BunitContext();
        bool asked = false;

        var prompt = ctx.Render<PromptButton>(p => p
            .Add(button => button.Lead, "Tap to ask").Add(button => button.Text, "Is breakfast included?")
            .Add(button => button.OnClick, () => asked = true));
        prompt.Find("button.prompt-button").Click();

        Assert.Multiple(() =>
        {
            Assert.That(prompt.Find(".prompt-button-lead").TextContent, Is.EqualTo("Tap to ask"));
            Assert.That(prompt.Find(".prompt-button-words").TextContent, Is.EqualTo("Is breakfast included?"));
            Assert.That(asked, Is.True);
        });
    }
}
