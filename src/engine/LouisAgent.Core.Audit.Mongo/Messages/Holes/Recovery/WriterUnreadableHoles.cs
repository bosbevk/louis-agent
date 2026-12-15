namespace LouisAgent.Core.Audit.Mongo.Messages.Holes.Recovery;

/// <summary>Where the record is kept, and the writer whose document doesn't read as a lease.</summary>
public sealed record WriterUnreadableHoles(string Where, string Writer);
