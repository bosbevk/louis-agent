namespace LouisAgent.Packs.Leads.Messages.Holes;

/// <summary>The lead mailed to the owner: when, who, how to reach them, and what they want.</summary>
public sealed record SentHoles(string At, string Name, string Contact, string Wants);
