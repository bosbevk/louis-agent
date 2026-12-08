namespace LouisAgent.Core.Agent.Messages.Holes.Audit;

/// <summary>The tool, and the field of its arguments, marked readable in the audit where it can't be.</summary>
public sealed record CatalogReadableMarkMisplacedHoles(string Tool, string Field);
