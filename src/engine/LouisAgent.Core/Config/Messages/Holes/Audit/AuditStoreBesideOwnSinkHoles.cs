namespace LouisAgent.Core.Config.Messages.Holes.Audit;

/// <summary>The audit store the setting names, as it is written there, and the kind of sink the program gave.</summary>
public sealed record AuditStoreBesideOwnSinkHoles(string Store, string Sink);
