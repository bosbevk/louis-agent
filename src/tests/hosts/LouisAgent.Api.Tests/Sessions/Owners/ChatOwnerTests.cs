using LouisAgent.Api.Sessions.Owners;

namespace LouisAgent.Api.Tests.Sessions.Owners;

/// <summary>
/// A chat answers to who opened it and to the key, and to nobody else: a person to their own, a visitor to the chat
/// whose secret they hold.
/// </summary>
public class ChatOwnerTests
{
    /// <summary>A person's chat answers to them and to the key, not to another person or a visitor.</summary>
    [Test]
    public void APersonsChat_AnswersToThemAndTheKeyOnly()
    {
        var owner = ChatOwner.Person("ann");

        Assert.Multiple(() =>
        {
            Assert.That(owner.AnswersTo(new SessionCaller(false, "ann")), Is.True);
            Assert.That(owner.AnswersTo(SessionCaller.Operator), Is.True);
            Assert.That(owner.AnswersTo(new SessionCaller(false, "bob")), Is.False);
            Assert.That(owner.AnswersTo(new SessionCaller(false)), Is.False);
        });
    }

    /// <summary>
    /// A visitor's chat answers to its own secret, never to another chat's or none, and keeps only the secret's hash.
    /// </summary>
    [Test]
    public void AVisitorsChat_AnswersToItsSecretOnly()
    {
        var owner = ChatOwner.Visitor(out string secret);
        ChatOwner.Visitor(out string another);

        Assert.Multiple(() =>
        {
            Assert.That(owner.AnswersTo(new SessionCaller(false, Secret: secret)), Is.True);
            Assert.That(owner.AnswersTo(new SessionCaller(false, Secret: another)), Is.False);
            Assert.That(owner.AnswersTo(new SessionCaller(false)), Is.False);
            Assert.That(owner.SecretHash, Is.Not.EqualTo(secret).And.Not.Null);
            Assert.That(secret, Is.Not.EqualTo(another));
        });
    }

    /// <summary>A chat only the key opened answers to the key alone, never to a person or a visitor.</summary>
    [Test]
    public void AKeyOnlyChat_AnswersToTheKeyAlone()
    {
        Assert.Multiple(() =>
        {
            Assert.That(ChatOwner.KeyOnly.AnswersTo(SessionCaller.Operator), Is.True);
            Assert.That(ChatOwner.KeyOnly.AnswersTo(new SessionCaller(false, "ann")), Is.False);
            Assert.That(ChatOwner.KeyOnly.AnswersTo(new SessionCaller(false, Secret: "x")), Is.False);
        });
    }
}
