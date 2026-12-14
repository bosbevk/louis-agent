namespace LouisAgent.Core.Audit.Mongo.Messages.Holes;

/// <summary>The database the setup runs in, and the format whose collections it makes.</summary>
public sealed record SetupCommandHoles(string Database, string Format);
