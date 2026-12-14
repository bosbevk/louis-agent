namespace LouisAgent.Core.Config.Messages.Holes.Audit;

/// <summary>The folder whose links led on too far, and the most links one path may lead through.</summary>
public sealed record FolderLinksTooManyHoles(string Folder, int Most);
