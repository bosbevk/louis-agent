namespace LouisAgent.Core.Audit.Mongo.Messages.Holes.Settings;

/// <summary>The months of retention the host's limits name, which the MongoDB store can't apply.</summary>
public sealed record RetentionBesideMongoHoles(int Months);
