namespace LouisAgent.Packs.Leads.Messages.Holes.Mail;

/// <summary>The subject of a demonstration's mail: which demonstration business, and who tried it.</summary>
public sealed record DemoMailSubjectHoles(string? Identity, string Name);
