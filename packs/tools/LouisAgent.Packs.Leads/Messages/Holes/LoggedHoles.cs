namespace LouisAgent.Packs.Leads.Messages.Holes;

/// <summary>The lead that went only to the log: who, how to reach them, and what they want.</summary>
public sealed record LoggedHoles(string Name, string Contact, string Wants);
