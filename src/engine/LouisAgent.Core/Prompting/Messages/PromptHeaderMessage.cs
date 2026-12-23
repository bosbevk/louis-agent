using System.ComponentModel;
using LouisAgent.Abstractions.Messages;
using LouisAgent.Core.Prompting.Messages.Holes.Fields;
using LouisAgent.Core.Prompting.Messages.Holes.Pairs;
using LouisAgent.Core.Prompting.Messages.Holes.Prompts;
using LouisAgent.Core.Prompting.Messages.Holes.Reading;

namespace LouisAgent.Core.Prompting.Messages;

/// <summary>
/// Why a prompt's header refused its file: each names the file and what to change, since a refused prompt
/// stops the host that reads it.
/// </summary>
public enum PromptHeaderMessage
{
    [Description("{Path}: the header opened with --- never closes: end it with a line of ---.")]
    [Holes(typeof(NotClosedHoles))]
    NotClosed,

    [Description("{Path}: the header isn't YAML the reader takes: {Reason}")]
    [Holes(typeof(NotYamlHoles))]
    NotYaml,

    [Description("""
                 {Path}: the header marks a value with & or points at one with *, which it may not. Write the value out where it belongs, and put a text that starts with & or * in quotes.
                 """)]
    [Holes(typeof(AnchorOrAliasUsedHoles))]
    AnchorOrAliasUsed,

    [Description("{Path}: the header has a key that is a list or a mapping. Every key is plain text, such as name.")]
    [Holes(typeof(KeyNotTextHoles))]
    KeyNotText,

    [Description("""
                 {Path}: the header has '{Key}', which nothing reads. It takes name, description and metadata (level, toolsets, load, script, loaded, model, effort).
                 """)]
    [Holes(typeof(KeyUnknownHoles))]
    KeyUnknown,

    [Description("{Path}: the header's '{Key}' must be text, such as toolsets: web, shops?")]
    [Holes(typeof(ValueNotTextHoles))]
    ValueNotText,

    [Description(
        "{Path}: the header's name '{Name}' must be '{Expected}': the file's own, or a skill's folder's for its " +
        "SKILL.md, a model's file beside it naming its base's.")]
    [Holes(typeof(NameNotTheFilesHoles))]
    NameNotTheFiles,

    [Description("{Path}: a model's file stands beside its base, and there is no {Base}: add it, or rename this one.")]
    [Holes(typeof(VariantWithoutBaseHoles))]
    VariantWithoutBase,

    [Description(
        "{Path}: only an identity's voice or skill, under agents/, has a model's file beside it; the principles and " +
        "the toolset guides are read alike by every model.")]
    [Holes(typeof(VariantOutsideAnIdentityHoles))]
    VariantOutsideAnIdentity,

    [Description(
        "{Path}: load: left-out belongs in a model's own file beside a skill, such as SKILL.qwen3.5.md; a skill's " +
        "SKILL.md says always or on-demand.")]
    [Holes(typeof(LeftOutNotAModelsSkillHoles))]
    LeftOutNotAModelsSkill,

    [Description("{Path}: a model's file names the toolsets its base {Base} names, since a session opens with those.")]
    [Holes(typeof(VariantToolsetsDifferHoles))]
    VariantToolsetsDiffer,

    [Description("{Path}: a model's file names the level its base {Base} names, since it stands in for that file.")]
    [Holes(typeof(VariantLevelDiffersHoles))]
    VariantLevelDiffers,

    [Description("""
                 {Path}: a model's file names the model and effort its base {Base} names, or none when it names none, since an ask runs the agent on the base's pair.
                 """)]
    [Holes(typeof(VariantPairDiffersHoles))]
    VariantPairDiffers,

    [Description("""
                 {Path}: the header names model and effort together under metadata, such as model: haiku and effort: low, or neither.
                 """)]
    [Holes(typeof(PairHalfNamedHoles))]
    PairHalfNamed,

    [Description("{Path}: '{Effort}' is not an effort. Supported: {Supported}.")]
    [Holes(typeof(PairEffortUnknownHoles))]
    PairEffortUnknown,

    [Description("""
                 {Path}: a lookup agent runs on the models its host sets for it, so its header names no model or effort.
                 """)]
    [Holes(typeof(PairOnALookupHoles))]
    PairOnALookup,

    [Description(
        "{Path}: the header needs a description of at most {Limit} characters: what the prompt does and when it is " +
        "loaded.")]
    [Holes(typeof(DescriptionMissingHoles))]
    DescriptionMissing,

    [Description("{Path}: '{Level}' is not a level. Supported: {Supported}.")]
    [Holes(typeof(LevelUnknownHoles))]
    LevelUnknown,

    [Description("{Path}: '{Load}' is not how a skill loads. Supported: {Supported}.")]
    [Holes(typeof(LoadUnknownHoles))]
    LoadUnknown,

    [Description("{Path}: an identity's skill says how it loads under metadata: load: always, or load: on-demand.")]
    [Holes(typeof(LoadMissingHoles))]
    LoadMissing,
}
