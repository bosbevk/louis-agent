namespace LouisAgent.Core.Audit.Messages.Holes.Chains;

/// <summary>
/// The store whose end went back, the last line this process wrote there, and the line its end is at now.
/// </summary>
public sealed record AuditEndWentBackHoles(string Where, long Written, long End);
