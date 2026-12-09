using LouisAgent.Abstractions.Prompts;
using LouisAgent.Choices;

namespace LouisAgent.Core.Prompting;

/// <summary>
/// The skill files core knows by name, by their path in core's project, built from the shared folder names
/// (<see cref="PromptFolder"/>, ADR 0043). A toolset's built-in skill is <c>PackToolset.SkillFile</c>'s, the same
/// path in core as in a pack.
/// </summary>
public static class SkillFiles
{
    /// <summary>
    /// The file that marks a demo's <c>skills/</c> as the skills folder when Agent:SkillsDirectory isn't set: no
    /// built-in file is on disk any more, and other folders are called Skills too (core's loader, the tests'
    /// mirror).
    /// </summary>
    internal const string FolderMarker = "README.md";

    /// <summary>
    /// The marker from the folder that holds <c>skills/</c>, which is what a search upward looks for.
    /// </summary>
    internal static string MarkedFolderPath { get; } = $"{PromptFolder.Skills.Wire()}/{FolderMarker}";

    /// <summary>
    /// What a skill the agent made takes, beside its <c>SKILL.md</c>: a JSON Schema, since no standard puts typed
    /// parameters in a <c>SKILL.md</c> and every model's tool takes its inputs as one.
    /// </summary>
    internal const string ParametersFile = "parameters.schema.json";

    /// <summary>The call a skill the agent made was proved with, and its answer.</summary>
    internal const string ExampleFile = "examples/example.json";

    /// <summary>
    /// Where a skill the agent made waits as a draft, until it is approved or rejected: the folder says its state, so
    /// a draft is never read as approved.
    /// </summary>
    internal const string DraftsFolder = "drafts";

    /// <summary>An approved skill's folder in the skills folder: <c>{name}</c>.</summary>
    internal static string ApprovedSkill(string name) => name;

    /// <summary>A draft's folder in the skills folder: <c>drafts/{name}</c>.</summary>
    internal static string DraftSkill(string name) => $"{DraftsFolder}/{name}";

    /// <summary>
    /// Where one draft is proved before it is published, <c>drafts/.staging/{attempt}</c>: no list reads it, so a
    /// draft that fails never touches the one waiting.
    /// </summary>
    internal static string Staging(string attempt) => $"{StagingFolder}/{attempt}";

    /// <summary>The folder every draft is proved in, one folder an attempt.</summary>
    internal const string StagingFolder = $"{DraftsFolder}/.staging";

    /// <summary>
    /// The principles (ADR 0020): first in every agent's prompt, so nothing later can push them aside.
    /// </summary>
    internal static string Principles { get; } = $"{PromptFolder.Shared.Wire()}/principles.md";

    /// <summary>
    /// The folder of an identity's skills, beside its voice (ADR 0114): <c>agents/{identity}/skills/</c>.
    /// </summary>
    public static string SkillsOf(string identity) =>
        $"{PromptFolder.Agents.Wire()}/{identity}/{PromptFolder.Skills.Wire()}/";

    /// <summary>
    /// Whether a prompt is a model's file beside a base, <c>voice.qwen3.5.md</c> beside <c>voice.md</c>: only those
    /// have a dot in the name (ADR 0114).
    /// </summary>
    public static bool IsVariant(string path) => Path.GetFileNameWithoutExtension(path).Contains('.');

    /// <summary>
    /// The base file a path stands beside: <c>a/SKILL.md</c> for <c>a/SKILL.tiny.md</c>, else the path.
    /// </summary>
    public static string BaseOf(string path)
    {
        string file = Path.GetFileName(path);
        int dot = file.IndexOf('.');
        return dot < 0 ? path : $"{path[..^file.Length]}{file[..dot]}{Path.GetExtension(file)}";
    }

    /// <summary>A model's file beside a prompt, by its key: <c>a/SKILL.tiny.md</c> for <c>a/SKILL.md</c>.</summary>
    public static string VariantOf(string basePath, string key) =>
        $"{basePath[..^Path.GetExtension(basePath).Length]}.{key}{Path.GetExtension(basePath)}";
}
