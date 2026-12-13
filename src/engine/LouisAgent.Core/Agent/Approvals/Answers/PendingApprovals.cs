using Microsoft.Extensions.AI;

namespace LouisAgent.Core.Agent.Approvals.Answers;

/// <summary>
/// What a chat's history says about its requests for approval: which it asked, which have their answer in it, and
/// which still wait, in the order they were asked. A history that can't say which call a request is for, one id on
/// two requests, one call on two requests, or a request for something other than a function's call, is unreadable,
/// and nothing in it is trusted.
/// </summary>
internal sealed class PendingApprovals
{
    /// <summary>Every request the history holds, by its id.</summary>
    private readonly Dictionary<string, ToolApprovalRequestContent> _asked;

    /// <summary>The ids whose answers the history holds.</summary>
    private readonly HashSet<string> _answered;

    /// <summary>What these messages say about their requests.</summary>
    private PendingApprovals(IReadOnlyList<ChatMessage> history)
    {
        var contents = history.SelectMany(message => message.Contents).ToList();
        var requests = contents.OfType<ToolApprovalRequestContent>().ToList();
        _asked = requests.DistinctBy(request => request.RequestId, StringComparer.Ordinal)
            .ToDictionary(request => request.RequestId, StringComparer.Ordinal);
        _answered = contents.OfType<ToolApprovalResponseContent>()
            .Select(response => response.RequestId).ToHashSet(StringComparer.Ordinal);
        int calls = requests.Select(request => request.ToolCall.CallId).Distinct(StringComparer.Ordinal).Count();
        Readable = _asked.Count == requests.Count && calls == requests.Count
                                                  && requests.All(request => request.ToolCall is FunctionCallContent);
        Waiting = [.. requests.Where(request => !_answered.Contains(request.RequestId))];
    }

    /// <summary>Each request says plainly which call it is for.</summary>
    public bool Readable { get; }

    /// <summary>The requests with no answer in the history, in the order they were asked.</summary>
    public IReadOnlyList<ToolApprovalRequestContent> Waiting { get; }

    /// <summary>What the chat's history says about its requests.</summary>
    public static PendingApprovals In(IReadOnlyList<ChatMessage> history) => new(history);

    /// <summary>The chat asked for this id.</summary>
    public bool HasAsked(string requestId) => _asked.ContainsKey(requestId);

    /// <summary>The history holds this id's answer.</summary>
    public bool HasAnswered(string requestId) => _answered.Contains(requestId);
}
