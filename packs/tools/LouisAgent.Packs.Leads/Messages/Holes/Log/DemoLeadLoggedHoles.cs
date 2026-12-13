namespace LouisAgent.Packs.Leads.Messages.Holes.Log;

/// <summary>The log line for a demonstration's lead that wasn't mailed: who, how to reach them, what and when.</summary>
public sealed record DemoLeadLoggedHoles(string Name, string Contact, string Wants, string At);
