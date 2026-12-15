namespace LouisAgent.Core.Audit.Mongo.Messages.Holes.Leases;

/// <summary>
/// Where the record is kept, the writer of this process that renewed no lease in time, how long it may go without one,
/// and its whole lease.
/// </summary>
public sealed record LeaseLapsedHoles(string Where, string Writer, TimeSpan Half, TimeSpan Lease);
