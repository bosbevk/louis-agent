namespace LouisAgent.Core.Audit.Mongo.Messages.Holes;

/// <summary>Where the record would be kept, the collection its lines go in, and the setup that makes it.</summary>
public sealed record LinesMissingHoles(string Where, string Collection, string Setup);
