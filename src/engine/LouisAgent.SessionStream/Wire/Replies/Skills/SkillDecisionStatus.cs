namespace LouisAgent.SessionStream.Wire.Replies.Skills;

/// <summary>What became of a decision about a skill the agent made. A refused decision changes nothing.</summary>
public enum SkillDecisionStatus
{
    /// <summary>The skill is where the decision put it.</summary>
    Decided,

    /// <summary>No draft has that name: never made, or decided already.</summary>
    NoDraft,

    /// <summary>The skill can be kept only for the chat that made it, and this chat didn't.</summary>
    NotThisChats,

    /// <summary>The draft isn't the one the decision was asked about: it changed since, or none was named.</summary>
    Changed
}
