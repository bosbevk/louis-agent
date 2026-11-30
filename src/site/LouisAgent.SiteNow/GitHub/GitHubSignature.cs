namespace LouisAgent.SiteNow.GitHub;

/// <summary>Who made or committed a commit, as GitHub writes it, with only the part we read: when.</summary>
public sealed record GitHubSignature(DateTimeOffset Date);
