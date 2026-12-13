namespace LouisAgent.Packs.Leads.Messages.Holes;

/// <summary>What the mail service answered: its status code and its own words.</summary>
public sealed record ServiceSaidNoHoles(int Status, string Body);
