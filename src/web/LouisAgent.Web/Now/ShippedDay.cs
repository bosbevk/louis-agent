namespace LouisAgent.Web.Now;

/// <summary>One day's landings: feature and cleanup headlines, two fix examples, and the total fix count.</summary>
public sealed record ShippedDay(DateOnly Day, IReadOnlyList<ShippedItem> Items, int Fixes);
