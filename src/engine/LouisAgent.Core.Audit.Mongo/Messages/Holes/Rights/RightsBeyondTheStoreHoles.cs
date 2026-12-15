namespace LouisAgent.Core.Audit.Mongo.Messages.Holes.Rights;

/// <summary>Where the record is kept, and the actions its address's user may take there beyond the store's own.</summary>
public sealed record RightsBeyondTheStoreHoles(string Where, string Actions);
