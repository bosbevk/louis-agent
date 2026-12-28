namespace LouisAgent.Accounts.Messages.Holes.SignInKeys;

/// <summary>The time given for each check of the sign-in keys' folder, and the range it must be in.</summary>
public sealed record SignInKeysCheckTimeoutHoles(string Given, TimeSpan Shortest, TimeSpan Longest);
