namespace LouisAgent.SiteNow.GitHub;

/// <summary>The commit inside GitHub's answer: its whole message and who committed it when.</summary>
public sealed record GitHubCommitDetail(string Message, GitHubSignature Committer);
