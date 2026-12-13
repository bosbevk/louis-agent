namespace LouisAgent.Packs.Leads.Messages.Holes.Mail;

/// <summary>A demonstration's mail body: the business tried, and who, how to reach them, what and when.</summary>
public sealed record DemoMailBodyHoles(string? Identity, string Name, string Contact, string Wants, string At);
