namespace LouisAgent.Packs.Leads.Messages.Holes;

/// <summary>
/// A demonstration's lead, mailed to the people behind the demonstration: when, who, how to reach them, and what
/// they want.
/// </summary>
public sealed record SentDemoHoles(string At, string Name, string Contact, string Wants);
