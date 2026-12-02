using LouisAgent.Abstractions.Words;
using LouisAgent.Site.Content.Landing.Parts;
using LouisAgent.Web.Controls.Showcase;
using LouisAgent.Web.Controls.Site.Product.Page;

namespace LouisAgent.Site.Content.Landing;

/// <summary>
/// What the landing's lists say. The morning's request is the one the guesthouse demo sends once its guest
/// says yes: Marike Botha, who asked about a sea-view room for a weekend with her dog and booked the garden room, the
/// one room that takes dogs. The demos are the showroom's three businesses, each shown by a picture of its own
/// website. How it works is three steps, each a small drawing and its sentence, and nothing is paid until the owner
/// has tested the site, as the Work with us page says.
/// </summary>
/// <remarks>
/// The landing's lists as data, so its sections only configure the framework's panels and facts (ADR 0125). Each
/// list is a dictionary factory keyed by an enum of its parts (ADR 0132), as the Work with us page's are. A row of
/// the request is the framework's <see cref="SlipRow"/>, what it is and what was asked, the same shape the demos'
/// booking cards were drawn from.
/// </remarks>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0125-a-site-is-configured-framework-components.md">ADR 0125: a site is configured framework components</seealso>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0132-words-come-from-a-dictionary-factory.md">ADR 0132: words come from a dictionary factory</seealso>
public static class LandingWords
{
    /// <summary>The request waiting for the guesthouse's owner in the morning, in the demo's own words.</summary>
    public static readonly PartWords<MorningFact, SlipRow> Morning =
        PartWords<MorningFact, SlipRow>.Of(fact => fact switch
        {
            MorningFact.WhoAsked => new("Who asked", "Marike Botha"),
            MorningFact.WhatFor =>
                new("What for", "Garden room for this Friday and Saturday night, two guests and a dog."),
            MorningFact.HowToReach => new("How to reach them", "marike@example.com"),
            _ => throw new ArgumentOutOfRangeException(nameof(fact))
        });

    /// <summary>The showroom's three businesses, each a way into its demo.</summary>
    public static readonly PartWords<LandingDemo, Shot> Demos =
        PartWords<LandingDemo, Shot>.Of(demo => demo switch
        {
            LandingDemo.LawPractice => new("A law practice", "It knows what it may not answer, and says so.",
                "images/showroom/koringland-site.webp", "/law-practice-demo", "koringland.example"),
            LandingDemo.Guesthouse => new("A guesthouse", "It opens the room that fits, not just the one asked for.",
                "images/showroom/seemeeu-site.webp", "/guesthouse-demo", "seemeeu.example"),
            LandingDemo.Restaurant => new("A restaurant", "It still answers at ten at night.",
                "images/showroom/wheatfield-site.webp", "/restaurant-demo", "wheatfieldkitchen.example"),
            _ => throw new ArgumentOutOfRangeException(nameof(demo))
        });

    /// <summary>The three steps from the first word to a site that is yours, each a drawing and a sentence.</summary>
    public static readonly PartWords<HowStep, DrawnStep> HowItWorks =
        PartWords<HowStep, DrawnStep>.Of(step => step switch
        {
            HowStep.YouTellUs => new("images/landing/step-sheet.svg",
                "You tell us your hours, your prices and your rules."),
            HowStep.WeBuildIt => new("images/landing/step-window.svg",
                "We build the site and its agent, and you test it before you pay."),
            HowStep.ItGoesLive => new("images/landing/step-yours.svg", "It goes live, and it is yours."),
            _ => throw new ArgumentOutOfRangeException(nameof(step))
        });
}
