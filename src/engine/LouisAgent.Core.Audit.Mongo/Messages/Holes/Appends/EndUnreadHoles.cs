namespace LouisAgent.Core.Audit.Mongo.Messages.Holes.Appends;

/// <summary>Where the record is kept, and why the driver says the line at its end couldn't be read.</summary>
public sealed record EndUnreadHoles(string Where, string Reason);
