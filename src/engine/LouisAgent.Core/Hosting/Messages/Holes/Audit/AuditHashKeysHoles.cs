namespace LouisAgent.Core.Hosting.Messages.Holes.Audit;

/// <summary>
/// The ids of the keys a host's audit hashes values under: an operator's, where it came from, and the process key a
/// visitor's hash under.
/// </summary>
public sealed record AuditHashKeysHoles(string OperatorKeyId, string Source, string VisitorKeyId);
