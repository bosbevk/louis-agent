namespace LouisAgent.Core.Audit.Mongo.Messages.Holes.Rights;

/// <summary>Where the record is kept, whose address's user's rights couldn't be read.</summary>
public sealed record RightsUnreadHoles(string Where);
