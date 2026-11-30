namespace LouisAgent.Web.Now;

/// <summary>One day's landings: the features and cleanups by their headlines, and the fixes only counted.</summary>
public sealed record ShippedDay(DateOnly Day, IReadOnlyList<ShippedItem> Items, int Fixes);
