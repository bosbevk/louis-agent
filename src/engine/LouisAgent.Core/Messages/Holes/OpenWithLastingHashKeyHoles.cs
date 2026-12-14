namespace LouisAgent.Core.Messages.Holes;

/// <summary>
/// A host that won't start open while a lasting hash key is set: the setting that let it serve without its key.
/// </summary>
public sealed record OpenWithLastingHashKeyHoles(string AuthSetting);
