using LouisAgent.Composition.Words;
using LouisAgent.Site.Content.Landing;
using LouisAgent.Site.Content.Landing.Parts;

namespace LouisAgent.Site.Tests.Content.Landing;

/// <summary>
/// The landing's lists of words come from a dictionary factory (ADR 0132), each keyed by an enum of its parts in a
/// <c>Parts</c> folder beside them, so every part has its words. The morning's request is the guesthouse demo's own:
/// the couple who asked about a weekend with their dog, booked into the one room that takes dogs.
/// </summary>
public class LandingWordsTests
{
    /// <summary>The morning's facts are a dictionary factory over the landing's own parts.</summary>
    [Test]
    public void TheMorning_IsAPartWordsOverItsOwnParts()
    {
        var type = typeof(LandingWords).GetField(nameof(LandingWords.Morning))!.FieldType;

        Assert.Multiple(() =>
        {
            Assert.That(type.IsGenericType && type.GetGenericTypeDefinition() == typeof(PartWords<,>), Is.True);
            Assert.That(type.GetGenericArguments()[0].Namespace, Is.EqualTo("LouisAgent.Site.Content.Landing.Parts"));
        });
    }

    /// <summary>Each fact of the morning's request has its words: what it is, and what was asked.</summary>
    [Test]
    public void EachMorningFact_HasItsWords([Values] MorningFact fact)
    {
        var words = LandingWords.Morning[fact];

        Assert.Multiple(() =>
        {
            Assert.That(words.Label, Is.Not.Empty, fact.ToString());
            Assert.That(words.Value, Is.Not.Empty, fact.ToString());
        });
    }

    /// <summary>
    /// The request waiting in the morning is the one the guesthouse demo sends on a yes: Marike Botha, the garden
    /// room for Friday and Saturday night for two and a dog, and the address she gave.
    /// </summary>
    [Test]
    public void TheMorningsRequest_IsTheGuesthouseDemosOwn()
    {
        Assert.Multiple(() =>
        {
            Assert.That(LandingWords.Morning[MorningFact.WhoAsked].Value, Is.EqualTo("Marike Botha"));
            Assert.That(LandingWords.Morning[MorningFact.WhatFor].Value,
                Does.Contain("garden room").And.Contain("Friday and Saturday").And.Contain("dog"));
            Assert.That(LandingWords.Morning[MorningFact.HowToReach].Value, Is.EqualTo("marike@example.com"));
        });
    }

    /// <summary>The demos are a dictionary factory over the landing's own parts too.</summary>
    [Test]
    public void TheDemos_IsAPartWordsOverItsOwnParts()
    {
        var type = typeof(LandingWords).GetField(nameof(LandingWords.Demos))!.FieldType;

        Assert.Multiple(() =>
        {
            Assert.That(type.IsGenericType && type.GetGenericTypeDefinition() == typeof(PartWords<,>), Is.True);
            Assert.That(type.GetGenericArguments()[0].Namespace, Is.EqualTo("LouisAgent.Site.Content.Landing.Parts"));
        });
    }

    /// <summary>
    /// Each demo leads to its own page and shows a photograph of its business's own website, beside the showroom's
    /// other pictures, with its made-up address in the window's bar.
    /// </summary>
    [TestCase(LandingDemo.LawPractice, "/law-practice-demo", "koringland", "koringland.example")]
    [TestCase(LandingDemo.Guesthouse, "/guesthouse-demo", "seemeeu", "seemeeu.example")]
    [TestCase(LandingDemo.Restaurant, "/restaurant-demo", "wheatfield", "wheatfieldkitchen.example")]
    public void EachDemo_LeadsToItsPage_WithAPhotographOfItsWebsite(LandingDemo demo, string page, string business,
        string address)
    {
        var shot = LandingWords.Demos[demo];

        Assert.Multiple(() =>
        {
            Assert.That(shot.Href, Is.EqualTo(page));
            Assert.That(shot.Image, Is.EqualTo($"images/showroom/{business}-site.webp"));
            Assert.That(shot.Address, Is.EqualTo(address));
            Assert.That(shot.Title, Is.Not.Empty);
            Assert.That(shot.Line, Is.Not.Empty);
        });
    }
}
