namespace LouisAgent.Web.Now;

/// <summary>A feature, cleanup or example fix that landed: its id, headline and any short detail.</summary>
public sealed record ShippedItem(string Id, string Headline, string? Detail = null, bool IsFix = false);
