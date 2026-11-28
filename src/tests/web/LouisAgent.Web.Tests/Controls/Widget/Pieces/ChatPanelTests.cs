using LouisAgent.Web.Controls.Widget.Pieces;

namespace LouisAgent.Web.Tests.Controls.Widget.Pieces;

/// <summary>
/// A chat's panel: a head with the agent's mark, a live dot, its label, a tag when it has one, and the window's
/// buttons, which fold the panel to its head or spread it wide; the chat under it.
/// </summary>
public class ChatPanelTests
{
    [Test]
    public void APanel_HasItsHead_AndItsChatUnder()
    {
        using var ctx = new BunitContext();

        var panel = ctx.Render<ChatPanel>(p => p
            .Add(chat => chat.Label, "Seemeeu's agent").Add(chat => chat.Mark, "<svg></svg>")
            .Add(chat => chat.Tag, "Live").Add(chat => chat.Class, "mock-widget")
            .AddChildContent("<div class=\"chat\">Hello</div>"));

        var root = panel.Find("div.chat-panel");
        Assert.Multiple(() =>
        {
            Assert.That(root.ClassList, Does.Contain("mock-widget"));
            Assert.That(root.QuerySelector(".chat-panel-head .chat-panel-mark svg"), Is.Not.Null);
            Assert.That(root.QuerySelector(".chat-panel-head .chat-panel-dot"), Is.Not.Null);
            Assert.That(root.QuerySelector(".chat-panel-label")!.TextContent, Is.EqualTo("Seemeeu's agent"));
            Assert.That(root.QuerySelector(".chat-panel-tag")!.TextContent, Is.EqualTo("Live"));
            Assert.That(root.QuerySelector(".chat-panel-body > .chat"), Is.Not.Null);
        });
    }

    [Test]
    public void ThePanel_FoldsToItsHead_AndAPlainOneHasNoMarkOrTag()
    {
        using var ctx = new BunitContext();

        var panel = ctx.Render<ChatPanel>(p => p.Add(chat => chat.Label, "Agent"));
        panel.FindAll(".chat-panel-head button")[0].Click();

        Assert.Multiple(() =>
        {
            Assert.That(panel.Find(".chat-panel").ClassList, Does.Contain("is-min"));
            Assert.That(panel.FindAll(".chat-panel-mark, .chat-panel-tag"), Is.Empty);
        });
    }
}
