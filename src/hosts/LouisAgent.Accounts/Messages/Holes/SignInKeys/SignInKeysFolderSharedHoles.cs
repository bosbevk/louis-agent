namespace LouisAgent.Accounts.Messages.Holes.SignInKeys;

/// <summary>The sign-in keys' folder, and the user the agent's own programs run as, who may reach it.</summary>
public sealed record SignInKeysFolderSharedHoles(string Folder, string Runner);
