using LouisAgent.Choices;

namespace LouisAgent.SessionStream.Wire.Requests.Skills;

/// <summary>
/// What the person decides about a skill the agent made: every chat may use it, only the chat that made it may, or
/// none may.
/// </summary>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0024-choices-are-enums.md">ADR 0024: choices are enums</seealso>
public enum SkillDecision
{
    /// <summary>It goes in the library, and every chat may use it.</summary>
    [WireName("approved")] Approved,

    /// <summary>The chat that made it may use it, and no other chat ever sees it.</summary>
    [WireName("this_chat_only")] ThisChatOnly,

    /// <summary>It is dropped, and no chat may use it.</summary>
    [WireName("rejected")] Rejected
}
