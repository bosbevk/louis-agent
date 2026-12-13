using LouisAgent.Abstractions.Sessions;
using LouisAgent.Core.Agent.Approvals.Answers;
using LouisAgent.Core.Agent.Audit.Authority;
using LouisAgent.Core.Audit.Hashing;
using LouisAgent.Core.Audit.Records;
using LouisAgent.Core.Audit.Records.Attribution;
using LouisAgent.Core.Audit.Records.Decisions;
using LouisAgent.Core.Usage.Records;
using LouisAgent.SessionStream.Wire.Requests.Approvals;
using Microsoft.Extensions.AI;

namespace LouisAgent.Core.Agent.Audit.Decisions;

/// <summary>
/// A person's answer to a request for approval, given in this process, kept with who the host said they were and when
/// they answered until it takes effect and goes on the record. Words written over a set waiting are their answer too,
/// and so is the engine's answer from an approval they gave earlier in the chat.
/// </summary>
/// <param name="Request">The id of the request answered.</param>
/// <param name="Call">The call the request was about.</param>
/// <param name="Decided">What the answer decided.</param>
/// <param name="By">
/// Whom the host named around the answer, or around the first answer a remembered one stands on; none when it named no
/// one, or when that first answer was read back from a saved history.
/// </param>
/// <param name="AnsweredAt">
/// When the person answered, on an approval or a rejection; none on words written over it or a remembered approval.
/// </param>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0138-a-call-waits-for-a-person-bound-to-its-answer.md">ADR 0138: a call waits for a person, bound to its answer</seealso>
internal sealed record GivenAnswer(
    string Request,
    FunctionCallContent Call,
    DecisionKind Decided,
    TurnPrincipal? By,
    DateTimeOffset? AnsweredAt)
{
    /// <summary>The person's choice about a request, from whom the host names now, answered at this time.</summary>
    public static GivenAnswer Of(ToolApprovalRequestContent request, ApprovalChoice choice,
        DateTimeOffset answeredAt) =>
        new(request.RequestId, (FunctionCallContent)request.ToolCall, DecidedBy(choice), TurnPrincipal.Current,
            answeredAt);

    /// <summary>A request the person's new words wrote over, from whom the host names now.</summary>
    public static GivenAnswer WrittenOver(ToolApprovalRequestContent request) =>
        new(request.RequestId, (FunctionCallContent)request.ToolCall, DecisionKind.WrittenOver, TurnPrincipal.Current,
            AnsweredAt: null);

    /// <summary>
    /// The engine's answer to a request for a call the person approved for this chat, standing on the first request
    /// they approved it in, from whom the host named around that answer.
    /// </summary>
    public static GivenAnswer Remembered(ToolApprovalRequestContent request, string firstRequest, TurnPrincipal? by) =>
        new(request.RequestId, (FunctionCallContent)request.ToolCall, DecisionKind.Remembered, by, AnsweredAt: null)
        {
            FirstRequest = firstRequest
        };

    /// <summary>The first request a remembered approval stands on; none on a person's own answer.</summary>
    public string? FirstRequest { get; private init; }

    /// <summary>Whether it lets its call run: the person said yes, now or earlier in the chat.</summary>
    public bool Approves =>
        Decided is DecisionKind.Approved or DecisionKind.ApprovedForThisChat or DecisionKind.Remembered;

    /// <summary>
    /// What decided it, and lets its call run when it approves: the person's answer to this request, or the first
    /// answer a remembered approval stands on.
    /// </summary>
    public AuditAuthority Authority =>
        FirstRequest is { } first ? AuditAuthority.OfRemembered(first) : AuditAuthority.OfAnswer(Request);

    /// <summary>Whether this answer lets that call run: it approves it, and it is the very call asked about.</summary>
    public bool Lets(FunctionCallContent call) =>
        Approves && call.CallId == Call.CallId && CallKey.Of(call) == CallKey.Of(Call);

    /// <summary>
    /// The answer's line in the running turn: from whom it came, what decided it, the first request a remembered one
    /// stands on, and its tool's name as kept. It holds no arguments, which the request's own line keeps.
    /// </summary>
    public AuditEvent.Decision LineFor(TurnAuthority authority, KeptToolName tool, AuditHashKey key,
        DateTimeOffset at)
    {
        UsageScope? turn = UsageScope.Current;
        // Whom the answer came from, as its host named them when it was given; in a visitor's turn, a visitor.
        AuditPrincipal principal = AuditPrincipal.Of(TurnIdentity.Current, By, turn?.Tags.Visitor);
        AuditAttribution attribution = authority.AnswerFor(principal, this) with { Cause = turn?.Tags.Cause };
        // A name kept only as its hash says which key it is under; nothing else on the line is hashed.
        return new AuditEvent.Decision(turn?.Session, turn?.Turn, turn?.Host, Call.CallId, Request, tool.Readable,
            Decided, FirstRequest, attribution, Arguments: null, tool.Hash is null ? null : key.Id, at)
        {
            ToolHash = tool.Hash,
            AnsweredAt = AnsweredAt
        };
    }

    /// <summary>What a person's choice decides.</summary>
    private static DecisionKind DecidedBy(ApprovalChoice choice) =>
        choice switch
        {
            ApprovalChoice.Approved => DecisionKind.Approved,
            ApprovalChoice.ApprovedForThisChat => DecisionKind.ApprovedForThisChat,
            ApprovalChoice.Rejected => DecisionKind.Rejected,
            _ => throw new ArgumentOutOfRangeException(nameof(choice), choice, null),
        };
}
