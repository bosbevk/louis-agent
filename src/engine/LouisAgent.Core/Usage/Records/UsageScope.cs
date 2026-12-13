using LouisAgent.Core.Usage.Budgets;
using LouisAgent.Core.Usage.Reports;

namespace LouisAgent.Core.Usage.Records;

/// <summary>
/// Ambient context for the requests of one turn, held in an <see cref="AsyncLocal{T}"/> so it flows across
/// <c>await</c> into the recording client without being passed through every call. A host opens one per turn;
/// disposing it restores the outer scope.
/// </summary>
/// <example>
/// From an ordinary async method (the CLI, the ACP server, the orchestrator):
/// <code>
/// using (UsageScope.Begin(UsagePurpose.Turn, host: "acp", session: id, turn: 3))
/// {
///     await foreach (var update in engine.StreamPromptAsync(...)) { ... }
/// }
/// </code>
/// From an async iterator (the API's SSE stream), where a scope it opens is lost at its first <c>yield</c>, activate
/// the scope around each step of the engine's stream instead:
/// <code>
/// using var usage = UsageScope.Begin(host: "api", session: id, turn: 3);
/// using (usage.Activate()) more = await updates.MoveNextAsync();
/// </code>
/// </example>
/// <remarks>
/// Ambient Context: the turn's facts reach the clients deep in the pipeline without every call passing them on. It
/// also carries the budgets' check (F7.2), Louis's pick over handing the check to the engine when it is built (the
/// budgets come after the engine in a site's start-up) and over a check only at the start of each turn (a long tool
/// loop would overshoot by a whole turn). The cost is a hidden dependency; with no check on the scope nothing is
/// checked, so a host that has no budgets changes nothing.
/// </remarks>
/// <seealso href="https://learn.microsoft.com/en-us/archive/blogs/ploeh/ambient-context">Seemann: Ambient Context</seealso>
public sealed class UsageScope : IDisposable
{
    private static readonly AsyncLocal<UsageScope?> CurrentScope = new();

    private readonly UsageScope? _outer;
    private readonly List<UsageRecord> _records = [];
    private readonly List<BudgetWarning> _warnings = [];
    private int _round;

    private UsageScope(UsageScope? outer, string purpose, string? host, string? session, int? turn, UsageTags tags,
        IBudgetCheck? check)
    {
        _outer = outer;
        Purpose = purpose;
        Host = host;
        Session = session;
        Turn = turn;
        Tags = tags;
        Check = check;
    }

    /// <summary>The innermost open scope, or null outside any scope.</summary>
    public static UsageScope? Current => CurrentScope.Value;

    /// <summary>
    /// Purpose of the requests made in this scope. <c>AgentEngine.StreamPromptAsync</c> switches it to
    /// <see cref="UsagePurpose.Continue"/> after a cut-off reply, for the rest of the turn.
    /// </summary>
    public string Purpose { get; set; }

    /// <summary>cli | acp | api | orchestrator.</summary>
    public string? Host { get; }

    /// <summary>The host's session id, if it has sessions.</summary>
    public string? Session { get; }

    /// <summary>User message number in the session, from 1.</summary>
    public int? Turn { get; }

    /// <summary>
    /// What the work is for (task, run, service, a visitor's day), set by whoever started it, e.g. the orchestrator for
    /// a fix.
    /// </summary>
    public UsageTags Tags { get; }

    /// <summary>What the host's budgets say before each request; none, and every request goes.</summary>
    public IBudgetCheck? Check { get; }

    /// <summary>
    /// Keeps a warning the budgets gave until the host sends it, and passes it to the outer scope, so a warning given
    /// in a summary's or a subagent's request reaches the turn.
    /// </summary>
    /// <remarks>Locked, for the same reason as <see cref="NextRound"/>.</remarks>
    public void Warn(BudgetWarning warning)
    {
        lock (_warnings) _warnings.Add(warning);
        _outer?.Warn(warning);
    }

    /// <summary>The warnings given since the last time they were taken, which the host now sends.</summary>
    public IReadOnlyList<BudgetWarning> TakeWarnings()
    {
        lock (_warnings)
        {
            IReadOnlyList<BudgetWarning> taken = [.. _warnings];
            _warnings.Clear();
            return taken;
        }
    }

    /// <summary>
    /// Opens a scope inside the current one. What isn't given is taken from the outer scope, so a summary's scope keeps
    /// the turn's host, session, turn, tags and check. Dispose it to restore the outer scope.
    /// </summary>
    public static UsageScope Begin(string purpose = UsagePurpose.Turn, string? host = null, string? session = null,
        int? turn = null,
        UsageTags? tags = null, IBudgetCheck? check = null)
    {
        UsageScope? outer = Current;
        UsageTags outerTags = outer?.Tags ?? UsageTags.None;
        UsageTags merged = tags is null
            ? outerTags
            : new UsageTags(tags.Task ?? outerTags.Task, tags.Run ?? outerTags.Run, tags.Service ?? outerTags.Service,
                tags.Parent ?? outerTags.Parent, tags.Visitor ?? outerTags.Visitor, tags.Cause ?? outerTags.Cause);
        var scope = new UsageScope(outer, purpose, host ?? outer?.Host, session ?? outer?.Session, turn ?? outer?.Turn,
            merged, check ?? outer?.Check);
        CurrentScope.Value = scope;
        return scope;
    }

    /// <summary>
    /// Makes this scope current until the result is disposed, then restores what was current before. For async
    /// iterators, which can't keep a scope current across a <c>yield</c>.
    /// </summary>
    public Activation Activate()
    {
        var activation = new Activation(this, CurrentScope.Value);
        CurrentScope.Value = this;
        return activation;
    }

    /// <summary>Undoes one <see cref="Activate"/>.</summary>
    public readonly struct Activation(UsageScope scope, UsageScope? previous) : IDisposable
    {
        /// <summary>Puts back the scope that was current before, unless a newer one has taken its place.</summary>
        public void Dispose()
        {
            if (CurrentScope.Value == scope) CurrentScope.Value = previous;
        }
    }

    /// <summary>
    /// Numbers the next request of this scope: 1, 2, 3… (F1-S1: a turn with 7 tool rounds has rounds 1–7).
    /// </summary>
    /// <remarks>
    /// Interlocked, because a summary request can run while another request of the same turn is in flight.
    /// </remarks>
    public int NextRound() => Interlocked.Increment(ref _round);

    /// <summary>
    /// Keeps a finished request's record (as the ledger stored it, with its cost) and passes it to the outer scope, so
    /// a summary's nested scope still counts toward its turn (F3-S1).
    /// </summary>
    /// <remarks>Locked, for the same reason as <see cref="NextRound"/>.</remarks>
    public void Add(UsageRecord record)
    {
        lock (_records) _records.Add(record);
        _outer?.Add(record);
    }

    /// <summary>
    /// The records of the requests made in this scope and in the scopes nested in it, in the order they finished.
    /// </summary>
    public IReadOnlyList<UsageRecord> Records
    {
        get
        {
            lock (_records) return [.. _records];
        }
    }

    /// <summary>
    /// What this scope's requests used and cost so far, totalled the same way as a ledger
    /// (<see cref="UsageReport.Total"/>) so a turn's line and a ledger report can't disagree.
    /// </summary>
    public UsageTotal Total() => UsageReport.Total(TotalKey, Records);

    /// <summary>
    /// The <see cref="UsageTotal.Key"/> of <see cref="Total"/>: one scope has one total, so there's nothing to group
    /// by.
    /// </summary>
    internal const string TotalKey = "scope";

    /// <summary>
    /// Restores the outer scope. Does nothing if a newer scope is current, so a late or double dispose is harmless.
    /// </summary>
    public void Dispose()
    {
        if (CurrentScope.Value == this) CurrentScope.Value = _outer;
    }
}
