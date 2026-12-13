namespace LouisAgent.Packs.Leads.Messages.Holes.Mail;

/// <summary>The body of a demonstration's mail: the business tried, and who, how to reach them, what and when.</summary>
public sealed record DemoMailBodyHoles(string? Identity, string Name, string Contact, string Wants, string At);
