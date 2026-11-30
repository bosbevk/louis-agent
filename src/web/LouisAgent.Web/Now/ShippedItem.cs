namespace LouisAgent.Web.Now;

/// <summary>A feature or a cleanup that landed: its id and its headline.</summary>
public sealed record ShippedItem(string Id, string Headline);
