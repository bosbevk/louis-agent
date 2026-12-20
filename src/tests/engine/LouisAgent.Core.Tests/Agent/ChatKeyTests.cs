using LouisAgent.Core.Agent;
using LouisAgent.Core.Agent.Audit.Authority;
using LouisAgent.Core.Agent.Turns;

namespace LouisAgent.Core.Tests.Agent;

/// <summary>
/// A chat has one key for its whole life, and code running inside a turn can ask which chat that turn belongs to:
/// the same key in each turn of one chat, another in another chat, and none when no turn is running.
/// </summary>
public class ChatKeyTests
{
    /// <summary>What a test's turn runs under.</summary>
    private static readonly TurnAuthority Authority = TurnAuthority.Of("keyed", policy: null, answers: []);

    /// <summary>The key of the chat whose turn is open, read while a turn of that chat is running.</summary>
    private static ChatKey? InATurnOf(Conversation chat)
    {
        using var turn = TurnTools.Begin([], chat, Authority);
        return ChatKey.Current;
    }

    /// <summary>Outside any turn there is no chat, so there is no key.</summary>
    [Test]
    public void OutsideATurn_ThereIsNoKey() => Assert.That(ChatKey.Current, Is.Null);

    /// <summary>Two turns of one chat are the same chat, so the key is the same object, and it is the chat's own.</summary>
    [Test]
    public void TwoTurnsOfOneChat_HaveTheSameKey()
    {
        var chat = new Conversation([]);

        var first = InATurnOf(chat);
        var second = InATurnOf(chat);

        Assert.Multiple(() =>
        {
            Assert.That(first, Is.Not.Null);
            Assert.That(first, Is.SameAs(second));
            Assert.That(first, Is.SameAs(chat.Key));
        });
    }

    /// <summary>Another chat has a key of its own.</summary>
    [Test]
    public void AnotherChat_HasAnotherKey()
    {
        var one = InATurnOf(new Conversation([]));
        var other = InATurnOf(new Conversation([]));

        Assert.Multiple(() =>
        {
            Assert.That(one, Is.Not.Null);
            Assert.That(one, Is.Not.SameAs(other));
        });
    }

    /// <summary>
    /// A child chat that an ask opens runs its turn inside its parent's, and has a key of its own while it runs;
    /// the parent's comes back when it ends.
    /// </summary>
    [Test]
    public void AChildChat_HasAKeyOfItsOwn_AndTheParentsComesBack()
    {
        var parent = new Conversation([]);
        var child = new Conversation([]);

        using var parentTurn = TurnTools.Begin([], parent, Authority);
        var inChild = InATurnOf(child);

        Assert.Multiple(() =>
        {
            Assert.That(inChild, Is.SameAs(child.Key));
            Assert.That(inChild, Is.Not.SameAs(parent.Key));
            Assert.That(ChatKey.Current, Is.SameAs(parent.Key));
        });
    }
}
