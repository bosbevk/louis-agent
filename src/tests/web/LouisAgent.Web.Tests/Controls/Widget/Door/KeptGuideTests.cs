using LouisAgent.Web.Api;
using LouisAgent.Web.Chats;
using LouisAgent.Web.Chats.Playing;
using LouisAgent.Web.Controls.Widget;
using LouisAgent.Web.Controls.Widget.Door;
using LouisAgent.Web.Storage;
using LouisAgent.Web.Text;
using ChatModel = LouisAgent.Web.Chats.Chat;

namespace LouisAgent.Web.Tests.Controls.Widget.Door;

/// <summary>What a guide in the corner is doing, kept apart from the widget that draws it.</summary>
public class KeptGuideTests
{
    /// <summary>
    /// A guide whose last message went with the page <c>/parts</c>, in a talk whose last message was refused as given;
    /// none, and it was answered.
    /// </summary>
    private static KeptGuide GuideAfter(MessageRefusal? refusal)
    {
        var settings = new ChatSettings();
        var last = new Turn
        {
            UserText = "Hello",
            Refusal = refusal
        };
        var talk = new ChatModel
        {
            SessionId = "sess_talk",
            Turns = [last]
        };
        var runner = new ChatRunner(new AgentApi(new HttpClient(), settings),
            new ChatStore(new RecordingJSRuntime(), settings), new ChatText(), () => Task.FromResult("sess_new"))
        {
            Chat = talk
        };
        return new KeptGuide
        {
            Runner = runner,
            PageSentFor = "/parts"
        };
    }

    /// <summary>
    /// Unfolded, the panel is open, and one folded to its head comes back to its normal size, so an answer is never
    /// hidden; one made large stays large.
    /// </summary>
    [TestCase(ChatWindowSize.Minimised, ChatWindowSize.Normal)]
    [TestCase(ChatWindowSize.Maximised, ChatWindowSize.Maximised)]
    public void Unfolded_ThePanelIsOpen_AndNeverFolded(ChatWindowSize before, ChatWindowSize after)
    {
        var kept = new KeptGuide { Size = before };

        kept.Unfold();

        Assert.That((kept.Open, kept.Size), Is.EqualTo((true, after)));
    }

    /// <summary>
    /// A page went with a message the API took, so its words go once; with a refused one it goes again.
    /// </summary>
    [TestCase(null, "/parts")]
    [TestCase(MessageRefusal.TooLong, null)]
    [TestCase(MessageRefusal.ChatIsFull, null)]
    public void ThePageSent_CountsOnlyWhenItsMessageWasTaken(MessageRefusal? refusal, string? page) =>
        Assert.That(GuideAfter(refusal).PageSentFor, Is.EqualTo(page));

    /// <summary>With no talk, before a first one or after opening one failed, no page has been sent.</summary>
    [Test]
    public void WithNoTalk_NoPageWasSent()
    {
        var kept = GuideAfter(refusal: null);

        kept.Runner!.Chat = null;

        Assert.That(kept.PageSentFor, Is.Null);
    }

    /// <summary>Left for a new one, the talk is gone; a guide no widget has drawn yet has none to leave.</summary>
    [Test]
    public async Task StartingANewChat_LetsTheTalkGo()
    {
        var kept = GuideAfter(MessageRefusal.ChatIsFull);

        await kept.StartNewChatAsync();

        Assert.Multiple(() =>
        {
            Assert.That(kept.Runner!.Chat, Is.Null);
            Assert.That(() => new KeptGuide().StartNewChatAsync(), Throws.Nothing);
        });
    }
}
