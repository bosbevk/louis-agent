namespace LouisAgent.Core.Config.Settings;

/// <summary>
/// One section of the host's configuration that its builder binds, and the options type it binds into. Each binding
/// keeps one on the host's services, so a program's settings can be listed from what it composes.
/// </summary>
/// <param name="Section">The section's path, such as <c>Agent</c> or <c>Packs:Docs</c>.</param>
/// <param name="Options">The type its values bind into, whose settable properties are its keys.</param>
public sealed record BoundSection(string Section, Type Options);
