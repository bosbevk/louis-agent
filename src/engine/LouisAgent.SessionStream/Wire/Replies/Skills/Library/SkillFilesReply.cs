namespace LouisAgent.SessionStream.Wire.Replies.Skills.Library;

/// <summary>
/// One version of a skill, every file of its folder, as its owner cut it: what another host lists, reads or runs.
/// </summary>
/// <param name="Name">The skill's name.</param>
/// <param name="Files">Every file of its folder.</param>
public sealed record SkillFilesReply(string Name, IReadOnlyList<SkillFileReply> Files)
{
    /// <summary>The hash of the draft version these files are; none for an approved skill.</summary>
    public string? Hash { get; init; }
}
