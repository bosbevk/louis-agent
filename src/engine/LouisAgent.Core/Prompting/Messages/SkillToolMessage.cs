using System.ComponentModel;
using LouisAgent.Abstractions.Messages;
using LouisAgent.Core.Prompting.Messages.Holes.Arguments;
using LouisAgent.Core.Prompting.Messages.Holes.Door;
using LouisAgent.Core.Prompting.Messages.Holes.Drafting;
using LouisAgent.Core.Prompting.Messages.Holes.Library;
using LouisAgent.Core.Prompting.Messages.Holes.Problems;
using LouisAgent.Core.Prompting.Messages.Holes.Running;

namespace LouisAgent.Core.Prompting.Messages;

/// <summary>
/// What a skill's tools answer the model: a call that doesn't fit the skill's parameters, each problem named
/// so the call can be fixed in one go, and a run that ran too long or printed nothing. Pinned in the tool-message
/// golden file.
/// </summary>
public enum SkillToolMessage
{
    [Description("The arguments must be a JSON object, one property for each of the skill's parameters.")]
    ArgumentsNotAnObject,

    [Description("'{Parameter}' is required, and the call left it out.")]
    [Holes(typeof(RequiredArgumentLeftOutHoles))]
    RequiredArgumentLeftOut,

    [Description("'{Parameter}' isn't one of this skill's parameters, which are {Known}.")]
    [Holes(typeof(ArgumentUnknownHoles))]
    ArgumentUnknown,

    [Description("'{Parameter}' must be {Expected}, and the call gave {Given}.")]
    [Holes(typeof(ArgumentWrongTypeHoles))]
    ArgumentWrongType,

    [Description("{Skill} ran past its {Seconds} seconds and was stopped. The end of what it printed: {Output}")]
    [Holes(typeof(SkillTimedOutHoles))]
    SkillTimedOut,

    [Description("{Skill} ran and printed nothing.")]
    [Holes(typeof(SkillRanNoOutputHoles))]
    SkillRanNoOutput,

    [Description("- {Name}: {Description}")]
    [Holes(typeof(SkillListedHoles))]
    SkillListed,

    [Description("No skills are approved yet.")]
    NoSkillsApproved,

    [Description(
        "'{Name}' can't be a skill's name: use lowercase letters, digits and hyphens, at most {Longest} characters, " +
        "such as word-count.")]
    [Holes(typeof(SkillNameInvalidHoles))]
    SkillNameInvalid,

    [Description("""
                 The parameters came as text. Send the JSON Schema itself as a JSON object, not a string that
                 holds it.
                 """)]
    ParametersSentAsText,

    [Description("""
                 The example came as text. Send the call's arguments as a JSON object, not a string that holds
                 them.
                 """)]
    ExampleSentAsText,

    [Description("""
                 The parameters are missing or aren't a JSON object. Send the JSON Schema of the skill's arguments
                 as a JSON object.
                 """)]
    ParametersNotAnObject,

    [Description("""
                 The example is missing or isn't a JSON object. Send the call's arguments as a JSON object, by
                 parameter name.
                 """)]
    ExampleNotAnObject,

    [Description("An approved skill is called {Name} already: give this one another name.")]
    [Holes(typeof(SkillAlreadyApprovedHoles))]
    SkillAlreadyApproved,

    [Description("{Name} is a built-in skill's name: give this one another name.")]
    [Holes(typeof(SkillNameBuiltInHoles))]
    SkillNameBuiltIn,

    [Description("{Skill} wasn't drafted. Fix each of these, then call CreateSkill again:\n{Problems}")]
    [Holes(typeof(DraftNotKeptHoles))]
    DraftNotKept,

    [Description("- {Field}: {Problem}")]
    [Holes(typeof(DraftProblemListedHoles))]
    DraftProblemListed,

    [Description("{Skill}'s example didn't run cleanly: {Answer}")]
    [Holes(typeof(ExampleFailedHoles))]
    ExampleFailed,

    [Description(
        "{Skill} is drafted and waits for the person's answer, so don't use it yet. Its example answered: {Answer}")]
    [Holes(typeof(SkillDraftedHoles))]
    SkillDrafted,

    [Description(
        "{Name}: {Description}\n\n{Instructions}\n\nIts parameters, a JSON Schema: {Parameters}\n\n" +
        "The call it was proved with, and its answer: {Example}")]
    [Holes(typeof(SkillReadHoles))]
    SkillRead,
    [Description("No example was kept.")] NoExampleKept,

    [Description("{Skill} didn't run, since the call doesn't fit it: {Problems} Its parameters: {Parameters}")]
    [Holes(typeof(ArgumentsDoNotFitHoles))]
    ArgumentsDoNotFit,

    [Description(
        "The person approved {Name}: it is approved for every chat, and this chat can keep using it through UseSkill.")]
    [Holes(typeof(DraftDecidedHoles))]
    DraftApprovedNote,

    [Description("The person rejected {Name}: its draft is deleted, and no chat can use it.")]
    [Holes(typeof(DraftDecidedHoles))]
    DraftRejectedNote,

    [Description("The person kept {Name} for this chat only: this chat can use it through UseSkill, and no other.")]
    [Holes(typeof(DraftDecidedHoles))]
    DraftKeptForThisChatNote,

    [Description("{Name} waits for the person to say whether it may be used, so it can't be used yet. Tell them.")]
    [Holes(typeof(DraftDecidedHoles))]
    DraftAwaitsDecision,

    [Description("<system-reminder>\n{Notes}\n</system-reminder>\n\n")]
    [Holes(typeof(SystemReminderHoles))]
    SystemReminder,

    [Description("No skill this chat may use is called {Name}. The ones it may use: {Available}.")]
    [Holes(typeof(NoSuchSkillForThisChatHoles))]
    NoSuchSkillForThisChat,

    [Description("The skills can't be reached now ({Reason}), so no skill can be used, made or decided on.")]
    [Holes(typeof(SkillsUnreachableHoles))]
    SkillsUnreachable,
}
