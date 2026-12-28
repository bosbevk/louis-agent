namespace LouisAgent.Accounts.Messages.Holes.SignInKeys;

/// <summary>A folder the file system can't follow to where it leads, and its error.</summary>
public sealed record SignInKeysFolderNotFollowedHoles(string Folder, string Error);
