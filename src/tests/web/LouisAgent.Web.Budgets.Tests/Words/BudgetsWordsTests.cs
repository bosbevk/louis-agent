using LouisAgent.Api.Contracts.Budgets;
using LouisAgent.Web.Budgets.Words;
using LouisAgent.Web.Budgets.Words.Parts;

namespace LouisAgent.Web.Budgets.Tests.Words;

/// <summary>
/// Every part of the budgets page, and every choice and problem of a budget, has its words (ADR 0132).
/// </summary>
public class BudgetsWordsTests
{
    /// <summary>No part of the page is left without its words.</summary>
    [Test]
    public void EveryPart_HasItsWords() =>
        Assert.That(Enum.GetValues<BudgetsPart>().Where(part => string.IsNullOrWhiteSpace(BudgetsWords.Words[part])),
            Is.Empty);

    /// <summary>Every choice of a budget, and every problem it can name, is said in words.</summary>
    [Test]
    public void EveryChoiceAndProblem_HasItsWords() =>
        Assert.Multiple(() =>
        {
            Assert.That(Enum.GetValues<BudgetFor>().Select(who => BudgetsWords.For[who]), Has.None.Empty);
            Assert.That(Enum.GetValues<BudgetScope>().Select(scope => BudgetsWords.Scope[scope]), Has.None.Empty);
            Assert.That(Enum.GetValues<BudgetAction>().Select(action => BudgetsWords.Action[action]), Has.None.Empty);
            Assert.That(Enum.GetValues<BudgetProblem>().Select(problem => BudgetsWords.Problem[problem]),
                Has.None.Empty);
        });

    /// <summary>
    /// No words of the page hold a colon or a semicolon: two clauses are two sentences (FX265: the card said "Not
    /// read: the admin key, or the API.").
    /// </summary>
    [Test]
    public void NoWords_HoldAColonOrASemicolon()
    {
        var words = Enum.GetValues<BudgetsPart>().Select(part => BudgetsWords.Words[part])
            .Concat(Enum.GetValues<BudgetProblem>().Select(problem => BudgetsWords.Problem[problem]));

        Assert.That(words.Where(text => text.Contains(':') || text.Contains(';')), Is.Empty);
    }
}
