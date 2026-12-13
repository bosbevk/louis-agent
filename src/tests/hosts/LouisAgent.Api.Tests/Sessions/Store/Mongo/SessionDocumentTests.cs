using LouisAgent.Api.Sessions.Opening;
using LouisAgent.Api.Sessions.Store.Mongo;
using LouisAgent.Api.Sessions.Store.Records;
using LouisAgent.Core.Config.Choices;
using LouisAgent.Core.Config.Models;

namespace LouisAgent.Api.Tests.Sessions.Store.Mongo;

/// <summary>
/// A chat's opening as the <c>sessions</c> collection keeps it holds the pair it runs on as its two words, and reads
/// back on the same pair, so a chat brought back from MongoDB resolves the pair it was stored on; words that don't
/// read back, for the pair or the format, are named as unreadable.
/// </summary>
public class SessionDocumentTests
{
    /// <summary>A chat opened on sonnet at low.</summary>
    private static StoredSession OnSonnet() => new("sess_paired",
        new SessionRequest(Pair: new ModelPair("sonnet", ThinkingEffort.Low)), DateTimeOffset.UnixEpoch, "Plan.");

    /// <summary>The document keeps the pair as its model word and its effort's wire name.</summary>
    [Test]
    public void TheDocument_KeepsThePairAsItsTwoWords()
    {
        var document = SessionDocument.Of(OnSonnet());

        Assert.That((document.Model, document.Effort), Is.EqualTo(("sonnet", "low")));
    }

    /// <summary>The document reads back on the pair it was kept on, and a chat on none on none.</summary>
    [Test]
    public void TheDocument_ReadsBackOnItsPair()
    {
        var unpaired = OnSonnet() with { Opening = new SessionRequest() };

        Assert.Multiple(() =>
        {
            Assert.That(SessionDocument.Of(OnSonnet()).ToStored().Opening.Pair,
                Is.EqualTo(new ModelPair("sonnet", ThinkingEffort.Low)));
            Assert.That(SessionDocument.Of(unpaired).ToStored().Opening.Pair, Is.Null);
        });
    }

    /// <summary>
    /// A chat opened held to the default pair reads back held, so brought back it still runs its agents on the
    /// default; one that wasn't reads back free.
    /// </summary>
    [Test]
    public void TheDocument_ReadsBackHeld_AsItWasOpened()
    {
        var held = OnSonnet() with { Opening = OnSonnet().Opening with { DefaultPairOnly = true } };

        Assert.Multiple(() =>
        {
            Assert.That(SessionDocument.Of(held).ToStored().Opening.DefaultPairOnly, Is.True);
            Assert.That(SessionDocument.Of(OnSonnet()).ToStored().Opening.DefaultPairOnly, Is.False);
        });
    }

    /// <summary>A document with neither pair word, or with both read, reads back with nothing unreadable.</summary>
    [Test]
    public void ADocumentOnNoPairOrOnAPair_HasNothingUnreadable()
    {
        var unpaired = OnSonnet() with { Opening = new SessionRequest() };

        Assert.That(new[] { SessionDocument.Of(unpaired), SessionDocument.Of(OnSonnet()) }
            .Select(document => document.ToStored().Unreadable), Is.All.Null);
    }

    /// <summary>
    /// Half a pair, or an effort that isn't one, reads back on no pair, naming the pair's stored words as unreadable.
    /// </summary>
    [TestCase("sonnet", null, "sonnet at ")]
    [TestCase(null, "low", " at low")]
    [TestCase("sonnet", "hihg", "sonnet at hihg")]
    public void APairThatDoesntRead_IsUnreadable_WithItsWords(string? model, string? effort, string words)
    {
        var stored = (SessionDocument.Of(OnSonnet()) with
        {
            Model = model,
            Effort = effort
        }).ToStored();

        Assert.That((stored.Opening.Pair, stored.Unreadable),
            Is.EqualTo(((ModelPair?)null, new UnreadableStored(StoredField.Pair, words))));
    }

    /// <summary>A format that isn't one is unreadable, naming its stored words, never read as Claude's.</summary>
    [Test]
    public void AFormatThatIsntOne_IsUnreadable_WithItsWords()
    {
        var stored = (SessionDocument.Of(OnSonnet()) with { Format = "xml" }).ToStored();

        Assert.That(stored.Unreadable, Is.EqualTo(new UnreadableStored(StoredField.Format, "xml")));
    }
}
