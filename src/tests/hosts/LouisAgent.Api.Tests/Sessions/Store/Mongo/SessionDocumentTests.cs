using LouisAgent.Api.Sessions.Opening;
using LouisAgent.Api.Sessions.Store.Mongo;
using LouisAgent.Api.Sessions.Store.Records;
using LouisAgent.Core.Config.Choices;
using LouisAgent.Core.Config.Models;

namespace LouisAgent.Api.Tests.Sessions.Store.Mongo;

/// <summary>
/// A chat's opening as the <c>sessions</c> collection keeps it holds the pair it runs on as its two words, and reads
/// back on the same pair, so a chat brought back from MongoDB resolves the pair it was stored on.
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
}
