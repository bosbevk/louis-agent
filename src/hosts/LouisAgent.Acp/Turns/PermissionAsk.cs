using System.Text.Json;
using LouisAgent.Abstractions.Messages;
using LouisAgent.Acp.Messages;
using LouisAgent.Acp.Protocol;
using LouisAgent.Acp.Protocol.Permissions;
using LouisAgent.Choices;
using LouisAgent.Core.Agent.Approvals.Questions;
using LouisAgent.Core.Agent.Turns;
using LouisAgent.SessionStream.Wire.Requests.Approvals;
using Microsoft.Extensions.AI;

namespace LouisAgent.Acp.Turns;

/// <summary>
/// Puts a call the host's policy asks about to Rider, through the protocol's own permission request: allow once, allow
/// this call for the rest of the chat unless it is asked about every time, or reject. Only a choice it offered allows
/// the call; a cancelled request, an error or an answer it doesn't know is a no.
/// </summary>
/// <seealso href="https://agentclientprotocol.com/protocol/tool-calls">ACP: tool calls, requesting permission</seealso>
internal sealed class PermissionAsk(ClientRequests requests)
{
    /// <summary>The choices offered, in the order Rider shows them, each with the words saying its scope.</summary>
    private static readonly IReadOnlyList<PermissionOption> Options =
    [
        Option(PermissionKind.AllowOnce, AcpUserText.AllowOnce),
        Option(PermissionKind.AllowAlways, AcpUserText.AllowForThisChat),
        Option(PermissionKind.RejectOnce, AcpUserText.RejectOnce)
    ];

    /// <summary>The choices for a call asked about every time: none that lasts longer than this call.</summary>
    private static readonly IReadOnlyList<PermissionOption> EachTimeOptions =
        [.. Options.Where(option => option.Kind != PermissionKind.AllowAlways)];

    /// <summary>Asks Rider about the call; the person's answer, or no when there is none to trust.</summary>
    public async Task<ApprovalChoice> AskAsync(string sessionId, ToolApprovalRequestContent request,
        CancellationToken cancellationToken)
    {
        if (request.ToolCall is not FunctionCallContent call) return ApprovalChoice.Rejected;
        string title = $"{call.Name} {ToolCallText.Describe(call.Arguments)}".Trim();
        var asked = new PermissionToolCall(call.CallId, title, ToolCards.Kind(call.Name), call.Arguments);
        bool isAskedEachTime = AskedEachTime.On(request);
        var offered = isAskedEachTime ? EachTimeOptions : Options;
        var parameters = new RequestPermissionParams(sessionId, asked, offered);
        var reply = await requests.AskAsync(RequestPermissionParams.Method, parameters, cancellationToken);
        return ChoiceOf(reply, isAskedEachTime);
    }

    /// <summary>The person's answer in the reply; no for a cancelled request, an error, or an unknown option.</summary>
    private static ApprovalChoice ChoiceOf(JsonElement? reply, bool isAskedEachTime)
    {
        if (reply is not { ValueKind: JsonValueKind.Object } result) return ApprovalChoice.Rejected;
        if (!result.TryGetProperty("outcome", out var outcome)) return ApprovalChoice.Rejected;
        if (outcome.ValueKind != JsonValueKind.Object) return ApprovalChoice.Rejected;
        // A cancelled request has no option; it allows nothing.
        if (!outcome.TryGetProperty("optionId", out var option)) return ApprovalChoice.Rejected;
        if (option.ValueKind != JsonValueKind.String) return ApprovalChoice.Rejected;
        if (!SettingChoice.TryParse(option.GetString(), out PermissionKind? kind)) return ApprovalChoice.Rejected;

        return kind switch
        {
            PermissionKind.AllowOnce => ApprovalChoice.Approved,
            // Not offered on a call asked about every time, so it is a no there.
            PermissionKind.AllowAlways when !isAskedEachTime => ApprovalChoice.ApprovedForThisChat,
            _ => ApprovalChoice.Rejected
        };
    }

    /// <summary>A choice whose id is its kind's own name.</summary>
    private static PermissionOption Option(PermissionKind kind, AcpUserText words) =>
        new(kind.Wire(), MessageText.Format(words), kind);
}
