using LouisAgent.Abstractions.Messages;
using LouisAgent.Packs.Site.Messages;
using LouisAgent.Packs.Site.Messages.Holes.Offers;

namespace LouisAgent.Packs.Site.Tools.Cards;

/// <summary>
/// What makes choices good cards: the answer the visitor reads over them, a question they answer, two to four of
/// them, each a short label (a button's words, sent back as the visitor's message) of its own, a reason of one line
/// at most, and one suggestion at most. The first thing wrong, in words the model can act on; nothing when they are
/// good.
/// </summary>
public static class OfferCheck
{
    /// <summary>The longest label, a button's words.</summary>
    public const int LabelLength = 40;

    /// <summary>The longest reason, one line under the label.</summary>
    public const int WhyLength = 80;

    /// <summary>What's wrong with the answer and its choices, or nothing when they make good cards.</summary>
    public static string? Problem(string answer, string question, IReadOnlyList<OfferChoice> choices)
    {
        if (string.IsNullOrWhiteSpace(answer)) return MessageText.Format(SiteToolMessage.OfferWithoutAnswer);
        if (string.IsNullOrWhiteSpace(question)) return MessageText.Format(SiteToolMessage.OfferWithoutQuestion);
        if (choices.Count is < 2 or > 4)
        {
            var count = new OfferCountHoles(choices.Count);
            return MessageText.Format(SiteToolMessage.OfferCount, count);
        }

        for (int at = 0; at < choices.Count; at++)
            if (ChoiceProblem(choices[at], at + 1) is { } problem)
                return problem;

        int suggested = choices.Count(choice => choice.Suggested);
        if (suggested > 1)
        {
            var suggestedTwice = new OfferSuggestedTwiceHoles(suggested);
            return MessageText.Format(SiteToolMessage.OfferSuggestedTwice, suggestedTwice);
        }

        var twice = choices.GroupBy(choice => choice.Label.Trim(), StringComparer.OrdinalIgnoreCase)
            .FirstOrDefault(same => same.Count() > 1);
        if (twice is null) return null;
        var sameLabel = new OfferSameLabelHoles(twice.Key);
        return MessageText.Format(SiteToolMessage.OfferSameLabel, sameLabel);
    }

    /// <summary>A choice's own problem: its label empty or too long, or its reason over a line.</summary>
    private static string? ChoiceProblem(OfferChoice choice, int number)
    {
        string label = choice.Label?.Trim() ?? "";
        if (label.Length is 0 or > LabelLength)
        {
            var badLabel = new OfferBadLabelHoles(number, label, label.Length, LabelLength);
            return MessageText.Format(SiteToolMessage.OfferBadLabel, badLabel);
        }

        if (choice.Why?.Trim() is not { Length: > WhyLength } why) return null;
        var longWhy = new OfferLongWhyHoles(number, why.Length, WhyLength);
        return MessageText.Format(SiteToolMessage.OfferLongWhy, longWhy);
    }
}
