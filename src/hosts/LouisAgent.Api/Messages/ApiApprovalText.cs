using System.ComponentModel;
using LouisAgent.Abstractions.Messages;
using LouisAgent.Api.Messages.Holes.Approvals;

namespace LouisAgent.Api.Messages;

/// <summary>
/// What the API answers a person deciding what the agent may do: an answer to a request for approval, going on once
/// none waits, and a decision about a skill the agent made, each refusal saying why; and what the skills' routes
/// answer another host asking for a skill to run.
/// </summary>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0009-message-text-as-enum-templates.md">ADR 0009: message text as enum templates</seealso>
public enum ApiApprovalText
{
    [Description("Send the answer: 'approved', 'approved_for_this_chat' or 'rejected'.")]
    ApprovalAnswerMissing,

    [Description("This chat asked for no approval '{RequestId}'.")]
    [Holes(typeof(ApprovalRequestUnknownHoles))]
    ApprovalRequestUnknown,

    [Description("The approval '{RequestId}' has its answer already, and the first answer stands.")]
    [Holes(typeof(ApprovalAlreadyAnsweredHoles))]
    ApprovalAlreadyAnswered,

    [Description("The approval '{RequestId}' still waits: asked every time, it takes only 'approved' or 'rejected'.")]
    [Holes(typeof(ApprovalAnswerNotOfferedHoles))]
    ApprovalAnswerNotOffered,

    [Description("This chat's history can't say which call an approval is for, so no answer is taken.")]
    ApprovalHistoryUnreadable,

    [Description("{Outstanding} approval(s) still wait for an answer; the chat goes on once each has one.")]
    [Holes(typeof(ApprovalsOutstandingHoles))]
    ApprovalsOutstanding,

    [Description("No approval waits for this chat to go on.")]
    NoApprovalsToGoOn,

    [Description("Send the decision: 'approved', 'this_chat_only' or 'rejected'.")]
    SkillDecisionMissing,

    [Description("Send the hash you read, 8 characters or more: an approval or a keep holds only for that version.")]
    SkillHashMissing,

    [Description("Only the chat's owner decides what the agent may do; a visitor's chat can't.")]
    VisitorMayNotDecide,

    [Description("No skill named '{Name}' may run in that version: it isn't approved, or the draft kept changed.")]
    [Holes(typeof(NoSkillToRunHoles))]
    NoSkillToRun,

    [Description("This API owns no skills seed: set Agent:SkillsSeedDirectory to the seed's folder.")]
    NoSkillSeed,

    [Description("The seed isn't version {Version}: name the version its .seed file holds.")]
    [Holes(typeof(NotTheSeedsVersionHoles))]
    NotTheSeedsVersion,
}
