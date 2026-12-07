namespace LouisAgent.Core.Agent.Messages.Holes.Audit;

/// <summary>The tool that wasn't run, since the audit couldn't record its call.</summary>
public sealed record AuditUnavailableHoles(string Tool);
