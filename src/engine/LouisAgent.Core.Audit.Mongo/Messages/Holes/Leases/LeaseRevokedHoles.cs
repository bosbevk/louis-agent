namespace LouisAgent.Core.Audit.Mongo.Messages.Holes.Leases;

/// <summary>Where the record is kept, and the writer of this process whose lease another writer revoked.</summary>
public sealed record LeaseRevokedHoles(string Where, string Writer);
