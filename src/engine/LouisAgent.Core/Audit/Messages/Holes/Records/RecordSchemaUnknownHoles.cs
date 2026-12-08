namespace LouisAgent.Core.Audit.Messages.Holes.Records;

/// <summary>The kind of a line, the schema it says it is, and the one this build reads.</summary>
public sealed record RecordSchemaUnknownHoles(string Kind, int Schema, int Reads);
