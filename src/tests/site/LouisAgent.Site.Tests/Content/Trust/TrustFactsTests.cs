using LouisAgent.Site.Content.Trust;
using LouisAgent.Site.Content.Trust.Parts;
using LouisAgent.Web.Words;

namespace LouisAgent.Site.Tests.Content.Trust;

/// <summary>
/// The trust page's words come from a dictionary factory (ADR 0132): each of its five lists is keyed by an enum of its
/// facts, in a <c>Parts</c> folder beside the content, so every fact has its words and none is a bare literal list.
/// </summary>
public class TrustFactsTests
{
    /// <summary>Each list, by its member's name.</summary>
    [TestCase(nameof(TrustFacts.WhereItRuns))]
    [TestCase(nameof(TrustFacts.YourData))]
    [TestCase(nameof(TrustFacts.AiSafety))]
    [TestCase(nameof(TrustFacts.IfSomethingBreaks))]
    [TestCase(nameof(TrustFacts.BeforePayingCustomers))]
    public void EachList_IsAPartWordsOverItsOwnParts(string list)
    {
        var type = typeof(TrustFacts).GetField(list)!.FieldType;

        Assert.Multiple(() =>
        {
            Assert.That(type.IsGenericType && type.GetGenericTypeDefinition() == typeof(PartWords<,>), Is.True,
                $"{list} is {type.Name}");
            Assert.That(type.GetGenericArguments().FirstOrDefault()?.Namespace,
                Is.EqualTo("LouisAgent.Site.Content.Trust.Parts"), list);
        });
    }

    /// <summary>The release fact says when the tests run and what stays in the registry, in plain words.</summary>
    [Test]
    public void TestedThenReleased_SaysWhenTheTestsRun_AndWhatStaysInTheRegistry()
    {
        string text = TrustFacts.IfSomethingBreaks[ContinuityFact.TestedThenReleased].Text;

        Assert.Multiple(() =>
        {
            Assert.That(text, Does.Contain("The tests run on each pull request, before a merge can happen."));
            Assert.That(text, Does.Contain(
                "The versions just before this one stay in the registry, so the site can go back to one."));
            Assert.That(text, Does.Contain("An older one is built again from its commit."));
            Assert.That(text, Does.Not.Contain("A merge runs the tests"));
            Assert.That(text, Does.Not.Contain("Earlier images stay in the registry."));
        });
    }
}
