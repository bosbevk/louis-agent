namespace LouisAgent.Accounts.Messages.Holes.Store.Locks;

/// <summary>How long a start waited for its turn to make the first sign-in key, and the lock it waited at.</summary>
public sealed record FirstSignInKeyWaitHoles(TimeSpan Waited, string Lock);
