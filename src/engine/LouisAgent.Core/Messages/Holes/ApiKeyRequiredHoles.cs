namespace LouisAgent.Core.Messages.Holes;

/// <summary>
/// A host that won't start without its key: the setting the key is read from, and the one that lets it serve without.
/// </summary>
public sealed record ApiKeyRequiredHoles(string Setting, string AuthSetting);
