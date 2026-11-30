using LouisAgent.Core.Agent;

namespace LouisAgent.Core.Tests.Agent;

/// <summary>
/// A chat keeps the names of the skills it drafted, each waiting for the person's decision, so only it finds them and
/// none can be used yet; another chat starts with none.
/// </summary>
public class ConversationDraftsTests
{
    /// <summary>A chat's drafts are the ones it made, each once, all waiting; a new chat has none.</summary>
    [Test]
    public void AChatsDrafts_AreTheOnesItMade_EachWaiting()
    {
        var chat = new Conversation([]);
        var other = new Conversation([]);

        chat.AwaitDecision("word-count");
        chat.AwaitDecision("line-count");
        chat.AwaitDecision("word-count");

        Assert.Multiple(() =>
        {
            Assert.That(chat.DraftsAwaitingDecision, Is.EquivalentTo(new[] { "word-count", "line-count" }));
            Assert.That(chat.Drafts, Is.Empty, "a draft is usable before the person decided");
            Assert.That(other.DraftsAwaitingDecision, Is.Empty);
        });
    }
}
