namespace LouisAgent.Core.Hosting.Builder.Messages.Holes.Settings;

/// <summary>A pack's setting the builder refused: its key in the host's configuration, and why.</summary>
public sealed record PackSettingRefusedHoles(string Key, string Reason);
