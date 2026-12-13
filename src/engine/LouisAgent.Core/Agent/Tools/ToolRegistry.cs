using LouisAgent.Core.Agent.Catalog;
using System.Reflection;
using LouisAgent.Abstractions.Logging;
using LouisAgent.Abstractions.Messages;
using LouisAgent.Abstractions.Tools;
using Microsoft.Extensions.AI;
using LouisAgent.Core.Logging;
using Microsoft.Extensions.Logging;
using LouisAgent.Core.Agent.Messages;
using LouisAgent.Core.Agent.Messages.Holes.Discovery;
using LouisAgent.Core.Agent.Messages.Holes.Toolsets;
using LouisAgent.Core.Agent.Audit;
using LouisAgent.Core.Agent.Audit.Arguments;
using LouisAgent.Core.Agent.Audit.Authority;
using LouisAgent.Core.Agent.Audit.Decisions;
using LouisAgent.Core.Agent.Replay;
using LouisAgent.Core.Audit.Hashing;
using LouisAgent.Core.Audit.Records;
using LouisAgent.Core.Audit.Records.Decisions;
using LouisAgent.Core.Audit.Sinks;
using LouisAgent.Core.Config.Limits;
using LouisAgent.Core.Sessions.Replay.Store;

namespace LouisAgent.Core.Agent.Tools;

/// <summary>
/// The agent's tools, kept in name order (ordinal), so the tool list, and with it the start of every request, is the
/// same bytes from one run to the next (the prompt cache is keyed by the exact prefix, and reflection's method order
/// isn't guaranteed). A tool added later (an agent-built one) still changes the list, as any change must. Tool
/// names are unique across all toolsets: a second tool with a name already in the list throws. When the model takes no
/// tools (<paramref name="supportsTools"/> false), it won't register tools discovered elsewhere either. When the engine
/// keeps recordings (<paramref name="replay"/>), every tool is recorded around as it comes in, so a free replay
/// plays back what each tool answered; every tool is audited around that through <paramref name="audit"/>, so each
/// call is in the record, timed by <paramref name="clock"/>, the real one, never the agent's own, its values hashed
/// under <paramref name="hashKey"/> and its readable values cut to <paramref name="limits"/>.
/// </summary>
internal sealed class ToolRegistry(
    IAuditSink audit,
    AuditHashKey hashKey,
    HostLimits limits,
    bool supportsTools = true,
    ReplayStore? replay = null,
    TimeProvider? clock = null)
{
    private static readonly ILogger Log = AgentLogging.For<ToolRegistry>();

    private static readonly Comparer<AITool> ByName =
        Comparer<AITool>.Create((a, b) => string.CompareOrdinal(a.Name, b.Name));

    /// <summary>
    /// The live list the engine sends with every request (<c>BeginTurn</c>, the loop's final request). Every open chat
    /// shares it, so a change reaches the next request of each.
    /// </summary>
    internal List<AITool> Live { get; } = [];

    /// <summary>How many tools there are.</summary>
    public int Count => Live.Count;

    /// <summary>The real clock the record's times are read from, never the agent's own.</summary>
    internal TimeProvider Clock => clock ?? TimeProvider.System;

    /// <summary>
    /// Adds a tool at its place in name order, recorded and audited around as the engine keeps them; a name already in
    /// the list throws.
    /// </summary>
    public void Add(AITool tool)
    {
        int at = Live.BinarySearch(tool, ByName);
        if (at >= 0)
        {
            var twice = new DuplicateToolNameHoles(tool.Name);
            throw new InvalidOperationException(MessageText.Format(AgentErrorMessage.DuplicateToolName, twice));
        }

        // Audited outside the recording, so a call played back from a recording is in the audit record too.
        AITool recorded = RecordedTool.Around(tool, replay);
        Live.Insert(~at, AuditedTool.Around(recorded, audit, hashKey, limits, Clock));
    }

    /// <summary>
    /// Adds every public instance method the object declares as a tool, named and described by the method, by the one
    /// rule the catalogue states (<see cref="AgentCatalog.ToolMethodsOfType"/>, <see cref="AgentCatalog.FunctionOf"/>),
    /// so what the engine registers is what the convertibility test checks; a description that states a limit says the
    /// object's own (<see cref="IToolDescriptionValues"/>).
    /// </summary>
    public void AddPublicMethods(object target)
    {
        var values = (target as IToolDescriptionValues)?.DescriptionValues;
        foreach (MethodInfo method in AgentCatalog.ToolMethodsOfType(target.GetType()))
            Add(AgentCatalog.FunctionOf(method, _ => target, values));
    }

    /// <summary>
    /// Takes a tool out of the list, the one given or the recorded or audited tool around it; false when it wasn't
    /// there.
    /// </summary>
    public bool Remove(AITool tool) => Live.RemoveAll(live => Holds(live, tool)) > 0;

    // Whether the tool in the list is the one given, or one of the wrappers the registry put around it.
    private static bool Holds(AITool live, AITool tool) =>
        ReferenceEquals(live, tool) || live switch
        {
            AuditedTool audited => audited.Wraps(tool),
            RecordedTool recorded => recorded.Wraps(tool),
            _ => false
        };

    /// <summary>
    /// Keeps the one tool named and drops every other, the clock included: a lookup agent gets one task and one tool,
    /// so its prompt lists exactly what it may call. Before the engine's first turn.
    /// </summary>
    public void KeepOnly(string name)
    {
        foreach (var other in Live.Where(t => !string.Equals(t.Name, name, StringComparison.Ordinal)).ToList())
            Remove(other);
    }

    /// <summary>
    /// Writes a decision about the model's call to a name no tool here has on the record every tool here writes to,
    /// each of its arguments a key no tool declares. A decision the record can't take throws.
    /// </summary>
    internal Task DecideUnknownAsync(DecisionKind decided, FunctionCallContent call, string request,
        CancellationToken cancellationToken)
    {
        AuditHashKey key = AuditedTool.KeyFor(hashKey);
        var arguments = new AIFunctionArguments(call.Arguments);
        AuditArguments kept = AuditArguments.OfUndeclared(arguments, key);
        KeptToolName tool = UnknownToolName.Kept(call.Name, key);
        AuditEvent.Decision decision = AuditedTool.DecisionOf(tool, decided, call.CallId, request, kept, key,
            Clock.GetUtcNow());
        return audit.WriteAsync(decision, cancellationToken);
    }

    /// <summary>
    /// Writes a person's answer on the record every tool here writes to, its tool named as its request's line named
    /// it: as the turn's tool when the turn sends one by that name, else as a name no tool has. A line the record can't
    /// take throws.
    /// </summary>
    internal Task RecordAnswerAsync(GivenAnswer answer, TurnAuthority authority, bool sent,
        CancellationToken cancellationToken)
    {
        AuditHashKey key = AuditedTool.KeyFor(hashKey);
        KeptToolName tool = sent
            ? new KeptToolName(answer.Call.Name, Hash: null)
            : UnknownToolName.Kept(answer.Call.Name, key);
        AuditEvent.Decision line = answer.LineFor(authority, tool, key, Clock.GetUtcNow());
        return audit.WriteAsync(line, cancellationToken);
    }

    /// <summary>
    /// Whether a tool has this name, case ignored.
    /// </summary>
    public bool Contains(string name, StringComparison comparison = StringComparison.Ordinal) =>
        Live.Any(t => t.Name.Equals(name, comparison));

    /// <summary>
    /// Notes a tool found outside the engine, such as one of Rider's. It only logs it for now, since running one needs
    /// a whole MCP client; false when its name is taken or the model takes no tools.
    /// </summary>
    public bool RegisterDiscovered(string name, string description)
    {
        if (!supportsTools)
        {
            var refused = new McpCannotRegisterHoles(name);
            Log.Log(LogLevel.Warning, AgentLogMessage.McpCannotRegister, refused, tag: "MCP");
            return false;
        }

        if (Contains(name))
        {
            var taken = new McpToolAlreadyRegisteredHoles(name);
            Log.Log(LogLevel.Information, AgentLogMessage.McpToolAlreadyRegistered, taken, tag: "MCP");
            return false;
        }

        var found = new McpToolDiscoveredHoles(name, description);
        Log.Log(LogLevel.Information, AgentLogMessage.McpToolDiscovered, found, tag: "MCP");
        return true;
    }
}
