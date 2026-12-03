namespace LouisAgent.SessionStream.Wire.Replies.Skills.Library;

/// <summary>One file of a skill's folder: where it sits in the folder, and what it holds.</summary>
/// <param name="Path">Its path inside the skill's folder, with forward slashes.</param>
/// <param name="Bytes">What it holds, as it is on disk.</param>
public sealed record SkillFileReply(string Path, byte[] Bytes);
