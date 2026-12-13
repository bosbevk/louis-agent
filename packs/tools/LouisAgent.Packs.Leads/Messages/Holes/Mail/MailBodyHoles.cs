namespace LouisAgent.Packs.Leads.Messages.Holes.Mail;

/// <summary>The body of the owner's mail: who, how to reach them, what they want and when.</summary>
public sealed record MailBodyHoles(string Name, string Contact, string Wants, string At);
