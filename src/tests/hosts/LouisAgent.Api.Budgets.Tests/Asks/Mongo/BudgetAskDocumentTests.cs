using LouisAgent.Api.Budgets.Asks.Mongo;
using LouisAgent.Api.Contracts.Budgets.Asks;

namespace LouisAgent.Api.Budgets.Tests.Asks.Mongo;

/// <summary>
/// An ask goes into its document under one id for its chat and budget, its answer by its wire name, and comes back as
/// it was; an answer the asks don't know fails loud instead of turning into another ask (F7.3).
/// </summary>
public class BudgetAskDocumentTests
{
    private static readonly BudgetAsk Approved = new("sess_1", "chat-cap", BudgetAskAnswer.Approved, 2,
        new DateTimeOffset(2026, 11, 30, 12, 0, 0, TimeSpan.Zero));

    /// <summary>The document is kept under its chat and budget together, its answer by its wire name.</summary>
    [Test]
    public void TheDocument_IsKeptUnderItsChatAndBudget_ItsAnswerByName()
    {
        var document = BudgetAskDocument.Of(Approved);

        Assert.Multiple(() =>
        {
            Assert.That(document.Id, Is.EqualTo(BudgetAskDocument.IdOf("sess_1", "chat-cap")));
            Assert.That(document.Answer, Is.EqualTo("approved"));
        });
    }

    /// <summary>An ask comes back from its document as it went in.</summary>
    [Test]
    public void AnAsk_ComesBackAsItWentIn() =>
        Assert.That(BudgetAskDocument.Of(Approved).ToAsk(), Is.EqualTo(Approved));

    /// <summary>An answer nobody knows fails loud, naming the ask and the word.</summary>
    [Test]
    public void AnUnknownAnswer_FailsLoud()
    {
        var unknown = BudgetAskDocument.Of(Approved) with { Answer = "maybe" };

        var failed = Assert.Throws<InvalidOperationException>(() => unknown.ToAsk());

        Assert.That(failed!.Message, Does.Contain("maybe"));
    }
}
