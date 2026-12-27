namespace LouisAgent.Accounts.Messages.Holes.SignInKeys;

/// <summary>The sign-in keys' folder that can't be used, and why.</summary>
public sealed record SignInKeysFolderUnusableHoles(string Folder, string Reason);
