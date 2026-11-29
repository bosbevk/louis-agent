using System.Net;
using LouisAgent.Web.Api;
using LouisAgent.Web.Chats;
using LouisAgent.Web.Chats.Words;
using LouisAgent.Web.Text;

namespace LouisAgent.Web.Tests.Chats.Words;

/// <summary>The words a chat writes of its own: a new chat's title, and an error in the app's words.</summary>
public class ChatWordsTests
{
    /// <summary>The app's words for the errors it knows, the API's message or the error's own for the rest.</summary>
    [Test]
    public void Describe_UsesTheAppsWords_ForTheErrorsItKnows()
    {
        var words = new ChatWords(new ChatText
        {
            NeedsKey = "Sleutel!",
            StillAnswering = "Wag!",
            ApiUnreachable = "Weg!"
        });

        Assert.That(words.Describe(new AgentApiException(HttpStatusCode.Unauthorized, "401")), Is.EqualTo("Sleutel!"));
        Assert.That(words.Describe(new AgentApiException(HttpStatusCode.Conflict, "409")), Is.EqualTo("Wag!"));
        Assert.That(words.Describe(new AgentApiException(HttpStatusCode.BadRequest, "Unknown toolset(s): x")),
            Is.EqualTo("Unknown toolset(s): x"));
        Assert.That(words.Describe(new HttpRequestException("socket")), Is.EqualTo("Weg!"));
        Assert.That(words.Describe(new InvalidOperationException("boom")), Is.EqualTo("boom"));
    }

    /// <summary>A chat's title is the first line, or the attachment, or the app's new chat.</summary>
    [Test]
    public void TitleFor_IsTheFirstLine_OrTheAttachment_OrTheAppsNewChat()
    {
        var words = new ChatWords(new ChatText { NewChat = "Nuwe gesprek" });

        Assert.That(words.WriteTitle("Hallo\ndaar", []), Is.EqualTo("Hallo daar"));
        Assert.That(words.WriteTitle("", [new Attachment("a.txt", "")]), Is.EqualTo("a.txt"));
        Assert.That(words.WriteTitle("", []), Is.EqualTo("Nuwe gesprek"));
        Assert.That(words.WriteTitle(new string('x', 60), []), Is.EqualTo(new string('x', 50) + "…"));
    }
}
