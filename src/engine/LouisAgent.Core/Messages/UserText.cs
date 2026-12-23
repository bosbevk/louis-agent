using LouisAgent.Core.Messages.Holes.Commands;
using LouisAgent.Core.Messages.Holes.Drafts;
using LouisAgent.Core.Messages.Holes.Drafts.Decisions;
using LouisAgent.Core.Messages.Holes.Tools;
using LouisAgent.Core.Messages.Holes.UsageFigures;
using LouisAgent.Core.Messages.Holes.UsageLines;
using System.ComponentModel;
using LouisAgent.Abstractions.Messages;

namespace LouisAgent.Core.Messages;

/// <summary>
/// Text people read: the replies to a typed command, what became of a draft, and the usage line under an answer.
/// Each member is named for what happened, and its [Description] is the text, with named holes filled by
/// MessageText.Format from the record its [Holes] names (core's guide, *Messages and logging*).
/// </summary>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0009-message-text-as-enum-templates.md">ADR 0009: message text as enum templates</seealso>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0119-declare-name-then-pass.md">ADR 0119: named types, declared, then passed</seealso>
public enum UserText
{
    [Description("turn: {Usage}")]
    [Holes(typeof(UsageTurnHoles))]
    UsageTurn,

    [Description("{Line} · session {Cost}")]
    [Holes(typeof(UsageWithSessionHoles))]
    UsageWithSession,

    [Description("No model requests in this session yet.")]
    UsageNoneYet,

    [Description("Session usage: {Usage}")]
    [Holes(typeof(UsageSessionHeadingHoles))]
    UsageSessionHeading,

    [Description("- {Purpose}: {Usage}")]
    [Holes(typeof(UsagePurposeHoles))]
    UsagePurpose,

    [Description("- tokens: {Input} input · {CacheWrite} cache write · {CacheRead} cache read · {Output} output")]
    [Holes(typeof(UsageTokensByKindHoles))]
    UsageTokensByKind,

    [Description("- rate: {Rate} on {AsOf} · {Charged} charged")]
    [Holes(typeof(UsageRateHoles))]
    UsageRate,

    [Description("- price unknown for {Requests}: the model isn't in the price table")]
    [Holes(typeof(UsageUnpricedHoles))]
    UsageUnpriced,

    [Description("{Requests} · {Tokens} tokens{Cached} · {Cost}")]
    [Holes(typeof(UsageTotalHoles))]
    UsageTotal,

    [Description(" ({Tokens} cached)")]
    [Holes(typeof(UsageCachedHoles))]
    UsageCached,

    [Description("price unknown")] UsagePriceUnknown,

    [Description("{Amount} + {Unpriced} unpriced")]
    [Holes(typeof(UsagePartlyPricedHoles))]
    UsagePartlyPriced,

    [Description("1 request")] UsageOneRequest,

    [Description("{Count} requests")]
    [Holes(typeof(UsageRequestsHoles))]
    UsageRequests,

    [Description("I don't know {Typed}, did you mean {Nearest}?")]
    [Holes(typeof(MistypedCommandHoles))]
    MistypedCommand,

    [Description("I don't know {Typed}. /help lists what you can type.")]
    [Holes(typeof(UnknownCommandHoles))]
    UnknownCommand,

    [Description("Usage: /approve <Name> <Hash>, the hash /skills shows.")]
    ApproveUsage,

    [Description("Usage: /reject <Name>")] RejectUsage,

    [Description("No draft named '{Name}' is waiting; /skills lists the drafts.")]
    [Holes(typeof(NoDraftNamedHoles))]
    NoDraftNamed,

    [Description("Usage isn't tracked in this session.")]
    UsageNotTracked,

    [Description(
        "Approved {Name}: this chat can use it now through UseSkill, and every chat from the next lists it.")]
    [Holes(typeof(DraftApprovedHoles))]
    DraftApproved,

    [Description("Rejected {Name}: its draft is deleted, and no chat can use it.")]
    [Holes(typeof(DraftRejectedHoles))]
    DraftRejected,

    [Description("Kept {Name} for this chat: it can use it now through UseSkill, and no other chat sees it.")]
    [Holes(typeof(DraftKeptForThisChatHoles))]
    DraftKeptForThisChat,

    [Description("{Name} was made in another chat, so only that chat can keep it for itself.")]
    [Holes(typeof(DraftNotThisChatsHoles))]
    DraftNotThisChats,

    [Description("{Name} isn't the version you were asked about, so nothing was decided: read it again, then decide.")]
    [Holes(typeof(DraftChangedHoles))]
    DraftChanged,

    [Description("Drafts waiting for /approve or /reject:")]
    DraftsHeading,

    [Description("- {Name}, version {Hash}: {Description} Proved with: {Example} Read all of it: /skills {Name}")]
    [Holes(typeof(DraftListedHoles))]
    DraftListed,

    [Description("""
                 {Name}, version {Hash}:

                 SKILL.md
                 {SkillFile}

                 {ParametersFile}
                 {Parameters}

                 {ScriptFile}
                 {Script}
                 """)]
    [Holes(typeof(DraftShownHoles))]
    DraftShown,

    [Description("No drafts are waiting.")]
    NoDraftsWaiting,

    [Description("Approved skills: {Names}.")]
    [Holes(typeof(ApprovedSkillsListedHoles))]
    ApprovedSkillsListed,

    [Description("No skills are approved yet.")]
    NoApprovedSkills,

    [Description("Needs your yes before it runs:")]
    ToolsThatWaitHeading,

    [Description("Doesn't need your yes:")]
    ToolsThatRunHeading,

    [Description("Never runs in this chat, since the program refuses it:")]
    ToolsRefusedHeading,

    [Description("- {Name}")]
    [Holes(typeof(ToolNamedHoles))]
    ToolNamed,

    [Description("- {Name}: {Description}")]
    [Holes(typeof(ToolListedHoles))]
    ToolListed,

    [Description("This chat has no tools.")]
    NoTools,

    [Description("Note: {Note}.")]
    [Holes(typeof(ToolsetNoteHoles))]
    ToolsetNote,

    [Description("Off now: {Note}.")]
    [Holes(typeof(ToolsetOffHoles))]
    ToolsetOff,
}
