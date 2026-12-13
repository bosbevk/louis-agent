namespace LouisAgent.Core.Audit.Records.Decisions;

/// <summary>
/// What was decided about a tool call: refused by the host's policy or because a visitor may approve nothing, put to
/// a person, or that person's answer, or an approval the chat remembered from an earlier answer.
/// </summary>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0024-choices-are-enums.md">ADR 0024: choices are enums</seealso>
public enum DecisionKind
{
    /// <summary>The host's policy refused the call, so it never ran.</summary>
    Refused,

    /// <summary>The policy would have asked, but a visitor may approve nothing, so the call was refused.</summary>
    RefusedToVisitor,

    /// <summary>The call was put to a person for approval.</summary>
    Asked,

    /// <summary>The person approved the call.</summary>
    Approved,

    /// <summary>The person approved the call, and every call like it, for the rest of the chat.</summary>
    ApprovedForThisChat,

    /// <summary>The person said no to the call.</summary>
    Rejected,

    /// <summary>The person wrote instead of answering, so the request was rejected.</summary>
    WrittenOver,

    /// <summary>An approval the person gave earlier in the chat, for this same call, answered it.</summary>
    Remembered,
}
