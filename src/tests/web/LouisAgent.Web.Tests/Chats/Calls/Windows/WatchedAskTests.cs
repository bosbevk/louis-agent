using LouisAgent.Web.Chats;
using LouisAgent.Web.Chats.Calls.Windows;

namespace LouisAgent.Web.Tests.Chats.Calls.Windows;

/// <summary>
/// The business's window carries on in the chat the guide's ask opened, which answers to the secret of the visitor's
/// chat with the guide; so the chat the window takes holds that secret.
/// </summary>
public class WatchedAskTests
{
    /// <summary>The chat on the business's session holds the secret of the chat it was asked from.</summary>
    [Test]
    public void TheBusinesssChat_HoldsTheSecretOfTheChatItWasAskedFrom()
    {
        var ask = new Block
        {
            Kind = BlockKind.Tool,
            ToolName = Delegation.AskToolName,
            ToolInput = """{"address":"shop","message":"A room for Friday?"}""",
            SubSessionId = "sess_shop",
            SubTurn = new Turn { UserText = "A room for Friday?" }
        };
        var watched = new WatchedAsk(ask, "the-guides-secret");

        watched.Look();

        Assert.That((watched.Chat?.SessionId, watched.Chat?.Secret), Is.EqualTo(("sess_shop", "the-guides-secret")));
    }
}
