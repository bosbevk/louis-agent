namespace LouisAgent.Accounts.Messages.Holes.SignInKeys;

/// <summary>The sign-in keys' folder, the folder on the way there that isn't the app's alone, and who reaches it.</summary>
public sealed record SignInKeysFolderAboveSharedHoles(string Folder, string Above, string Runner);
