namespace LouisAgent.Core.Audit.Mongo.Messages.Holes;

/// <summary>Where the record is kept, and how long a line tried to find its place at the end.</summary>
public sealed record AppendTimedOutHoles(string Where, TimeSpan Wait);
