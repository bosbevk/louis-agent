namespace LouisAgent.Packs.Leads.Messages.Holes;

/// <summary>A demonstration's lead that went only to the log: who, how to reach them, and what they want.</summary>
public sealed record LoggedDemoHoles(string Name, string Contact, string Wants);
