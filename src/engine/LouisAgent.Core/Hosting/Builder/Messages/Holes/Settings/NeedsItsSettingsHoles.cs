namespace LouisAgent.Core.Hosting.Builder.Messages.Holes.Settings;

/// <summary>
/// What needs its settings: a pack or an identity, its type's name, and the call the host adds it with.
/// </summary>
public sealed record NeedsItsSettingsHoles(string Kind, string Name, string Add);
