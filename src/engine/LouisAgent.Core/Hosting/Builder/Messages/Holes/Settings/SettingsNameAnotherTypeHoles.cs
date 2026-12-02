namespace LouisAgent.Core.Hosting.Builder.Messages.Holes.Settings;

/// <summary>
/// A pack's settings that name another type as themselves: their own type's name, and the one they name.
/// </summary>
public sealed record SettingsNameAnotherTypeHoles(string Type, string Declared);
