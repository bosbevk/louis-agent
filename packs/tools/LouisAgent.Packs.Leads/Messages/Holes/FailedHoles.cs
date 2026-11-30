namespace LouisAgent.Packs.Leads.Messages.Holes;

/// <summary>Why the mail service didn't take the lead, in its own words.</summary>
public sealed record FailedHoles(string Reason);
