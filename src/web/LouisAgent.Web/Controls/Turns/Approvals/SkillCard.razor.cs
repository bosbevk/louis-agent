using LouisAgent.SessionStream.Wire.Requests.Skills;
using LouisAgent.Web.Chats.Approvals;
using LouisAgent.Web.Chats.Approvals.Skills;
using Microsoft.AspNetCore.Components;

namespace LouisAgent.Web.Controls.Turns.Approvals;

/// <summary>
/// The card that asks the person about a skill the agent made: every chat may use it, only this chat, or none, then
/// the decision; the decision itself goes to whoever runs the chat.
/// </summary>
public partial class SkillCard
{
    /// <summary>The skill the card asks about.</summary>
    [Parameter, EditorRequired]
    public DraftedSkill Skill { get; set; } = default!;

    /// <summary>Told of the person's decision.</summary>
    [Parameter]
    public EventCallback<SkillAnswer> OnDecide { get; set; }

    /// <summary>Someone decides through this chat; a recording, say, has nobody, and draws no buttons.</summary>
    [Parameter]
    public bool CanDecide { get; set; } = true;

    /// <summary>What the card asks, in the app's words.</summary>
    private string Asks => string.Format(Text.Approvals.MadeASkill, Skill.Name);

    /// <summary>
    /// Where to read the whole skill before deciding, and the short hash of the version the buttons decide on; none
    /// when the stream gave no hash.
    /// </summary>
    private string? ReadIt =>
        Skill.Hash is { } hash ? string.Format(Text.Approvals.ReadTheSkill, Skill.Name, ShortHash.Of(hash)) : null;

    /// <summary>The line that shows the decision once taken, in the app's words.</summary>
    private string Decided => Skill.Decision switch
    {
        SkillDecision.Approved => Text.Approvals.ApprovedForEveryChat,
        SkillDecision.ThisChatOnly => Text.Approvals.KeptForThisChat,
        _ => Text.Approvals.Rejected
    };

    /// <summary>Every chat may use the skill.</summary>
    private Task ApproveAsync() => DecideAsync(SkillDecision.Approved);

    /// <summary>Only this chat may use the skill.</summary>
    private Task KeepAsync() => DecideAsync(SkillDecision.ThisChatOnly);

    /// <summary>No chat may use the skill.</summary>
    private Task RejectAsync() => DecideAsync(SkillDecision.Rejected);

    /// <summary>Hands the decision on for this skill.</summary>
    private Task DecideAsync(SkillDecision decision)
    {
        var answer = new SkillAnswer(Skill, decision);
        return OnDecide.InvokeAsync(answer);
    }
}
