namespace LouisAgent.Packs.Leads.Messages.Holes.Log;

/// <summary>The log line for a lead that wasn't mailed: who, how to reach them, what they want and when.</summary>
public sealed record LeadLoggedHoles(string Name, string Contact, string Wants, string At);
