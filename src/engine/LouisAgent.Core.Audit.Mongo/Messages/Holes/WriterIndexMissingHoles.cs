namespace LouisAgent.Core.Audit.Mongo.Messages.Holes;

/// <summary>Where the record would be kept, the index its lines lack, and the setup that makes it.</summary>
public sealed record WriterIndexMissingHoles(string Where, string Index, string Setup);
