using LouisAgent.Abstractions.Messages;
using LouisAgent.Core.Messages;
using LouisAgent.Core.Messages.Holes.Drafts;
using LouisAgent.Core.Messages.Holes.Drafts.Decisions;
using LouisAgent.Core.Prompting.Headers.Agent.Library;
using LouisAgent.Core.Prompting.Messages;
using LouisAgent.Core.Prompting.Messages.Holes.Door;
using LouisAgent.SessionStream.Wire.Replies.Skills;
using LouisAgent.SessionStream.Wire.Requests.Skills;

namespace LouisAgent.Core.Agent.Commands;

/// <summary>
/// The person's decision about a skill the agent made, the one operation behind the chat's buttons and the typed
/// /approve and /reject: approved puts the draft in the library for every chat, only this chat keeps it for the chat
/// that made it, rejected drops it. The chat's model is told what was decided on its next turn.
/// </summary>
/// <remarks>
/// One operation, two ways in: the buttons and the typed commands call this and nothing else, so neither has rules of
/// its own, and a decision repeated through either is refused the same way, the draft no longer being one.
/// </remarks>
internal sealed class SkillDecisions(Func<SkillLibrary> library)
{
    /// <summary>Takes the decision, or says why it can't, the person's words either way.</summary>
    /// <param name="chat">The chat the decision was made in; none for a decision made outside one.</param>
    public SkillDecisionReceipt Decide(Conversation? chat, string name, SkillDecision decision) => decision switch
    {
        SkillDecision.Approved => FromTheLibrary(library().Approve(name), chat, name,
            SkillToolMessage.DraftApprovedNote),
        SkillDecision.Rejected => FromTheLibrary(library().Reject(name), chat, name,
            SkillToolMessage.DraftRejectedNote),
        _ => KeepForThisChat(chat, name)
    };

    /// <summary>
    /// The library's answer to an approval or a rejection, the chat told; refused when no draft has the name.
    /// </summary>
    private static SkillDecisionReceipt FromTheLibrary(string? reply, Conversation? chat, string name,
        SkillToolMessage note)
    {
        if (reply is null) return NoDraft(name);

        chat?.ForgetDraft(name);
        Tell(chat, name, note);
        return new SkillDecisionReceipt(SkillDecisionStatus.Decided, reply);
    }

    /// <summary>
    /// The draft kept for the chat that made it; refused when no draft has the name, or when this chat didn't make it.
    /// </summary>
    private SkillDecisionReceipt KeepForThisChat(Conversation? chat, string name)
    {
        if (!library().IsDraft(name)) return NoDraft(name);
        if (chat is null || !(chat.DraftsAwaitingDecision.Contains(name) || chat.Drafts.Contains(name)))
        {
            var elsewhere = new DraftNotThisChatsHoles(name);
            return new SkillDecisionReceipt(SkillDecisionStatus.NotThisChats,
                MessageText.Format(UserText.DraftNotThisChats, elsewhere));
        }

        chat.KeepForThisChat(name);
        Tell(chat, name, SkillToolMessage.DraftKeptForThisChatNote);
        var kept = new DraftKeptForThisChatHoles(name);
        return new SkillDecisionReceipt(SkillDecisionStatus.Decided,
            MessageText.Format(UserText.DraftKeptForThisChat, kept));
    }

    /// <summary>A note for the chat's model, which never sees the decision itself, on its next turn.</summary>
    private static void Tell(Conversation? chat, string name, SkillToolMessage note)
    {
        var decided = new DraftDecidedHoles(name);
        chat?.Note(MessageText.Format(note, decided));
    }

    /// <summary>The refusal for a name no draft has: never made, or decided already.</summary>
    private static SkillDecisionReceipt NoDraft(string name)
    {
        var missing = new NoDraftNamedHoles(name);
        return new SkillDecisionReceipt(SkillDecisionStatus.NoDraft,
            MessageText.Format(UserText.NoDraftNamed, missing));
    }
}
