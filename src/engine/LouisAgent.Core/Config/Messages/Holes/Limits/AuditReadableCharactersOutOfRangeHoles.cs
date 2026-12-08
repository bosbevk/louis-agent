namespace LouisAgent.Core.Config.Messages.Holes.Limits;

/// <summary>The fewest and the most readable characters a host may let the audit keep of one value.</summary>
public sealed record AuditReadableCharactersOutOfRangeHoles(int Fewest, int Most);
