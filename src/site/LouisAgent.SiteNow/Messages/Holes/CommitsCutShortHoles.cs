namespace LouisAgent.SiteNow.Messages.Holes;

/// <summary>
/// The holes of <see cref="NowLogMessage.CommitsCutShort"/>: how many pages a round read, and how many commits it kept.
/// </summary>
public sealed record CommitsCutShortHoles(int Pages, int Commits);
