using LouisAgent.Cli.Screens;
using LouisAgent.Core.Agent.Approvals;
using LouisAgent.Core.Agent.Turns;
using LouisAgent.SessionStream.Wire.Requests.Approvals;
using Microsoft.Extensions.AI;

namespace LouisAgent.Cli.Replies;

/// <summary>
/// Remembers what became of each call, for the whole chat. It goes by what the chat itself knows, never by a tool's own
/// words, and says "may have run" wherever it can't be sure, since a person repeats a call that reads as never run.
/// </summary>
/// <remarks>
/// Correlation Identifier: a call, the question about it and its result come at different times, some only with the
/// next message, so each is matched by the call's id. Counting results instead would give one call another's word as
/// soon as a call nobody was asked about came between them.
/// </remarks>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0138-a-call-waits-for-a-person-bound-to-its-answer.md">ADR 0138: a call waits for a person, bound to its answer</seealso>
internal sealed class CallStates
{
    /// <summary>
    /// What the chat knows of a call by its id before the engine sends it back: the person refused it, or left its set
    /// unfinished.
    /// </summary>
    private readonly Dictionary<string, ToolOutcome> _marks = new(StringComparer.Ordinal);

    /// <summary>
    /// The ids whose call already ended in this chat. The engine never sends back a refused or dropped call with such
    /// an id, so a mark on it would wait for a call that does run.
    /// </summary>
    private readonly HashSet<string> _endedIds = new(StringComparer.Ordinal);

    /// <summary>The calls that have no result yet, in the order they came.</summary>
    private readonly List<OpenCall> _open = [];

    /// <summary>How many calls the engine dropped that the chat never asked about, so their ids aren't known.</summary>
    private int _droppedUnasked;

    /// <summary>No call the chat already knows something about is still to come back.</summary>
    private bool _settled = true;

    /// <summary>
    /// The tools of the calls that run now, by name. A call the chat knows won't run isn't among them, though its
    /// result is still to come.
    /// </summary>
    public IReadOnlyList<string> Running =>
        _open.Where(call => call.Known is null).Select(call => call.Name).ToList();

    /// <summary>These calls are being asked about, and none runs unless every question gets its answer.</summary>
    public void MarkNotRun(IReadOnlyList<ToolApprovalRequestContent> asked)
    {
        foreach (var request in asked) Mark(request.ToolCall.CallId, ToolOutcome.NotRun);
        _settled = false;
    }

    /// <summary>Every question has its answer: a call the person refused never runs, and the others do.</summary>
    public void MarkAnswered(IReadOnlyList<ToolApprovalRequestContent> asked, IReadOnlyList<ApprovalChoice> answers)
    {
        foreach (var (request, answer) in asked.Zip(answers))
        {
            if (answer is ApprovalChoice.Rejected) Mark(request.ToolCall.CallId, ToolOutcome.Refused);
            else _marks.Remove(request.ToolCall.CallId);
        }

        _droppedUnasked = 0;
        _settled = false;
    }

    /// <summary>The engine dropped a set the person didn't finish, and says how many calls were in it.</summary>
    public void CountDropped(ApprovalsWrittenOverContent dropped)
    {
        // One allowed for the chat earlier was never asked about, so it shows only as one more than the chat marked.
        // One whose id couldn't be marked counts too, and the numbers then don't match, which reads may have run.
        _droppedUnasked = dropped.RequestIds.Count - _marks.Values.Count(mark => mark is ToolOutcome.NotRun);
        _settled = false;
    }

    /// <summary>A call came. What the chat knows of its id is that one call's, and is used up by it.</summary>
    public void Open(FunctionCallContent call)
    {
        var opened = new OpenCall(call)
        {
            Known = _marks.Remove(call.CallId, out var mark) ? mark : null
        };
        _open.Add(opened);

        if (_open.Count == 1) return;
        foreach (var beside in _open) beside.HasOthersBeside = true;
    }

    /// <summary>
    /// The model spoke, or a result came. Every call the engine had to send back has come by then, so what is left of
    /// what the chat knew is let go.
    /// </summary>
    public void Settle()
    {
        if (_settled) return;
        _settled = true;

        // A call the chat never asked about was dropped with the others only when the numbers say so exactly.
        bool besideDropped = _open.Exists(call => call.Known is ToolOutcome.NotRun);
        var unknown = _open.FindAll(call => call.Known is null);
        bool allDropped = besideDropped && unknown.Count == _droppedUnasked;
        if (besideDropped || _droppedUnasked != 0)
            foreach (var call in unknown)
                call.Known = allDropped ? ToolOutcome.NotRun : ToolOutcome.MayHaveRun;

        _marks.Clear();
        _droppedUnasked = 0;
    }

    /// <summary>A result came, for the earliest open call with its id.</summary>
    public EndedCall End(FunctionResultContent result)
    {
        Settle();
        _endedIds.Add(result.CallId);
        int ended = _open.FindIndex(call => string.Equals(call.Id, result.CallId, StringComparison.Ordinal));
        if (ended < 0) return new EndedCall(OutcomeOf(result, known: null), Call: null);

        var call = _open[ended];
        _open.RemoveAt(ended);
        return new EndedCall(OutcomeOf(result, call.Known), call.ShownName);
    }

    /// <summary>The reply is over: a call still open will get no result, and nobody can say whether it ran.</summary>
    public IReadOnlyList<EndedCall> CutOff()
    {
        List<EndedCall> cutOff = [.. _open.Select(call => new EndedCall(ToolOutcome.MayHaveRun, call.ShownName))];
        // The engine gives such a call a result of its own in the chat's history, so its id has ended too.
        _endedIds.UnionWith(_open.Select(call => call.Id));
        _open.Clear();
        return cutOff;
    }

    /// <summary>Remembers this of the call that will come back with the id, unless none will.</summary>
    private void Mark(string id, ToolOutcome known)
    {
        if (!_endedIds.Contains(id)) _marks[id] = known;
    }

    /// <summary>What became of a call that has its result; an exception proves that it ran.</summary>
    private static ToolOutcome OutcomeOf(FunctionResultContent result, ToolOutcome? known) =>
        result.Exception is null ? known ?? ToolOutcome.Done : ToolOutcome.Failed;

    /// <summary>A call that has no result yet.</summary>
    private sealed class OpenCall(FunctionCallContent call)
    {
        /// <summary>The id its result will carry.</summary>
        public string Id => call.CallId;

        /// <summary>The tool's name.</summary>
        public string Name => call.Name;

        /// <summary>What the chat knows of it before its result; none for an ordinary call.</summary>
        public ToolOutcome? Known { get; set; }

        /// <summary>Another call was open at the same time, so its result says which call it was.</summary>
        public bool HasOthersBeside { get; set; }

        /// <summary>The tool and its arguments as its own line showed them, when a reader must know which.</summary>
        public string? ShownName =>
            HasOthersBeside ? $"{call.Name} {ToolCallText.Describe(call.Arguments)}".TrimEnd() : null;
    }
}
