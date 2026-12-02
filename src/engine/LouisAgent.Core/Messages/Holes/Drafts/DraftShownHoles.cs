namespace LouisAgent.Core.Messages.Holes.Drafts;

/// <summary>
/// A draft shown whole: its name, its short hash, its <c>SKILL.md</c>, its parameters file's name and text, and its
/// script's path and text.
/// </summary>
public sealed record DraftShownHoles(
    string Name,
    string Hash,
    string SkillFile,
    string ParametersFile,
    string Parameters,
    string ScriptFile,
    string Script);
