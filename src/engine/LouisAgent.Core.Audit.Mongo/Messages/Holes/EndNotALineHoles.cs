using LouisAgent.Core.Audit.Integrity.Reading;

namespace LouisAgent.Core.Audit.Mongo.Messages.Holes;

/// <summary>Where the record is kept, the place of the line at its end, and why that line doesn't read.</summary>
public sealed record EndNotALineHoles(string Where, long Sequence, EnvelopeProblem? Problem);
