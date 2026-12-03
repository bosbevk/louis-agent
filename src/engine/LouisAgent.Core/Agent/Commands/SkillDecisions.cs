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
internal sealed class SkillDecisions(Func<ISkillLibrary> library)
{
    /// <summary>Takes the decision, or says why it can't, the person's words either way.</summary>
    /// <param name="chat">The chat the decision was made in; none for a decision made outside one.</param>
    /// <param name="name">The draft's name.</param>
    /// <param name="decision">What the person decided.</param>
    /// <param name="hash">
    /// The hash of the version the person was shown; an approval or a keep holds only for that version, and a
    /// rejection needs none, since dropping a draft keeps nothing unread.
    /// </param>
    /// <param name="cancellationToken">Ends the wait for the skills' owner.</param>
    public Task<SkillDecisionReceipt> DecideAsync(Conversation? chat, string name, SkillDecision decision,
        string? hash, CancellationToken cancellationToken) =>
        decision switch
        {
            SkillDecision.Approved => ApproveAsync(chat, name, hash, cancellationToken),
            SkillDecision.Rejected => RejectAsync(chat, name, cancellationToken),
            _ => KeepForThisChatAsync(chat, name, hash, cancellationToken)
        };

    /// <summary>The draft approved for every chat, the chat told; refused when another version waits.</summary>
    private async Task<SkillDecisionReceipt> ApproveAsync(Conversation? chat, string name, string? hash,
        CancellationToken cancellationToken)
    {
        var status = await library().ApproveAsync(name, hash, cancellationToken);
        if (status != SkillDecisionStatus.Decided) return Refused(status, name);

        var approved = new DraftApprovedHoles(name);
        return Told(chat, name, SkillToolMessage.DraftApprovedNote,
            MessageText.Format(UserText.DraftApproved, approved));
    }

    /// <summary>The draft dropped, whichever version waits, the chat told; refused when none waits.</summary>
    private async Task<SkillDecisionReceipt> RejectAsync(Conversation? chat, string name,
        CancellationToken cancellationToken)
    {
        var status = await library().RejectAsync(name, cancellationToken);
        if (status != SkillDecisionStatus.Decided) return Refused(status, name);

        var rejected = new DraftRejectedHoles(name);
        return Told(chat, name, SkillToolMessage.DraftRejectedNote,
            MessageText.Format(UserText.DraftRejected, rejected));
    }

    /// <summary>
    /// The version shown kept for the chat that made it; refused when no draft has the name, when this chat didn't
    /// make it, or when another version waits.
    /// </summary>
    private async Task<SkillDecisionReceipt> KeepForThisChatAsync(Conversation? chat, string name, string? hash,
        CancellationToken cancellationToken)
    {
        var waiting = await library().HashOfAsync(name, cancellationToken);
        if (waiting is null) return Refused(SkillDecisionStatus.NoDraft, name);
        if (chat is null || !MadeTheWaitingDraft(chat, name, waiting))
            return Refused(SkillDecisionStatus.NotThisChats, name);

        var status = await library().KeepAsync(name, hash, kept => chat.KeepForThisChat(name, kept),
            cancellationToken);
        if (status != SkillDecisionStatus.Decided) return Refused(status, name);

        var decided = new DraftDecidedHoles(name);
        chat.Note(MessageText.Format(SkillToolMessage.DraftKeptForThisChatNote, decided));
        var kept = new DraftKeptForThisChatHoles(name);
        return new SkillDecisionReceipt(SkillDecisionStatus.Decided,
            MessageText.Format(UserText.DraftKeptForThisChat, kept));
    }

    /// <summary>
    /// The version waiting is this chat's: it waits on it, or it is the very version the chat kept, never another
    /// chat's newer draft of the name.
    /// </summary>
    private static bool MadeTheWaitingDraft(Conversation chat, string name, SkillDraftHash waiting) =>
        chat.DraftsAwaitingDecision.Contains(name) ||
        (chat.Drafts.TryGetValue(name, out var kept) && kept == waiting);

    /// <summary>
    /// A decision taken: the draft is no longer this chat's to wait on, and its model reads the note on its next turn,
    /// since it never sees the decision itself.
    /// </summary>
    private static SkillDecisionReceipt Told(Conversation? chat, string name, SkillToolMessage note, string reply)
    {
        chat?.ForgetDraft(name);
        var decided = new DraftDecidedHoles(name);
        chat?.Note(MessageText.Format(note, decided));
        return new SkillDecisionReceipt(SkillDecisionStatus.Decided, reply);
    }

    /// <summary>A refused decision, in the person's words for why.</summary>
    private static SkillDecisionReceipt Refused(SkillDecisionStatus status, string name)
    {
        string reply = status switch
        {
            SkillDecisionStatus.NoDraft => NoDraftReply(name),
            SkillDecisionStatus.NotThisChats => NotThisChatsReply(name),
            _ => ChangedReply(name)
        };
        return new SkillDecisionReceipt(status, reply);
    }

    /// <summary>For a name no draft has: never made, or decided already.</summary>
    private static string NoDraftReply(string name)
    {
        var missing = new NoDraftNamedHoles(name);
        return MessageText.Format(UserText.NoDraftNamed, missing);
    }

    /// <summary>For a draft another chat made.</summary>
    private static string NotThisChatsReply(string name)
    {
        var elsewhere = new DraftNotThisChatsHoles(name);
        return MessageText.Format(UserText.DraftNotThisChats, elsewhere);
    }

    /// <summary>For a draft that isn't the version the decision was asked about.</summary>
    private static string ChangedReply(string name)
    {
        var changed = new DraftChangedHoles(name);
        return MessageText.Format(UserText.DraftChanged, changed);
    }
}
