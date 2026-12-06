namespace LouisAgent.Packs.Site.Messages.Holes.Offers;

/// <summary>Which choice's label is wrong, what it says, how long it is, and the most it may be.</summary>
public sealed record OfferBadLabelHoles(int Number, string Label, int Length, int Most);
