namespace LouisAgent.SessionStream.Wire.Requests.Skills;

/// <summary>
/// What the person decides about a skill the agent made: every chat may use it, only the chat that made it may, or
/// none may.
/// </summary>
public enum SkillDecision
{
    /// <summary>It goes in the library, and every chat may use it.</summary>
    Approved,

    /// <summary>The chat that made it may use it, and no other chat ever sees it.</summary>
    ThisChatOnly,

    /// <summary>It is dropped, and no chat may use it.</summary>
    Rejected
}
