using LouisAgent.Abstractions.Logging;
using LouisAgent.Core.Agent;
using LouisAgent.Core.Agent.Tools;
using LouisAgent.Core.Agent.Tools.Origins;
using LouisAgent.Core.Logging;
using LouisAgent.Mcp.Messages;
using LouisAgent.Mcp.Messages.Holes;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging;
using ModelContextProtocol.Server;

namespace LouisAgent.Mcp.Tools;

/// <summary>
/// Mirrors <see cref="AgentEngine.Tools"/> into the MCP tool collection. Changing the collection makes the server
/// send notifications/tools/list_changed, so clients see UseSkill's list of skills change, on an approval or a
/// reload, without reconnecting.
/// </summary>
public static class EngineToolSync
{
    /// <summary>
    /// Publishes the engine's own tools now, and again every time the engine's tool list changes. One that came from
    /// another server is never published.
    /// </summary>
    public static void Attach(AgentEngine engine, McpServerPrimitiveCollection<McpServerTool> collection)
    {
        // Name -> (engine function, its published MCP tool, description at publish time).
        var published =
            new Dictionary<string, (AIFunction Function, McpServerTool Tool, string Description)>(
                StringComparer.Ordinal);
        object gate = new();

        /// <summary>
        /// Takes down the tools that are gone or changed, and puts up the ones the client doesn't have yet.
        /// </summary>
        void Sync()
        {
            lock (gate)
            {
                // One list_changed notification per sync, not one per added/removed tool.
                using var _ = collection.DeferChangedEvents();
                // No policy stands in front of a call from here, so a tool another server gave us stays with us.
                var current = engine.Tools.OfType<AIFunction>().Where(f => ToolOrigin.Of(f) is null)
                    .ToDictionary(f => f.Name, StringComparer.Ordinal);

                foreach (var (name, entry) in published.ToList())
                {
                    // A tool whose description changed (UseSkill's list, after an approval) is republished.
                    if (current.TryGetValue(name, out var function) && ReferenceEquals(function, entry.Function) &&
                        function.Description == entry.Description)
                        continue;

                    collection.Remove(entry.Tool);
                    published.Remove(name);
                }

                foreach (var (name, function) in current)
                {
                    if (published.ContainsKey(name)) continue;

                    var tool = McpServerTool.Create(function, AnnotatedFrom(ToolEffect.Of(function)));
                    if (collection.TryAdd(tool))
                    {
                        published[name] = (function, tool, function.Description);
                        continue;
                    }

                    var taken = new ToolNameTakenHoles(name);
                    AgentLogging.LoggerFactory.CreateLogger("LouisAgent.Mcp").Log(LogLevel.Information,
                        McpLogMessage.ToolNameTaken, taken, tag: "MCP");
                }
            }
        }

        Sync();
        engine.ToolsChanged += Sync;
    }

    /// <summary>
    /// A tool's options with MCP's four annotations from what it does to the world, so a client sees the same effect
    /// the engine's policy reads.
    /// </summary>
    private static McpServerToolCreateOptions AnnotatedFrom(ToolEffect effect) => new()
    {
        ReadOnly = effect.ReadOnly,
        Destructive = effect.Destructive,
        Idempotent = effect.Idempotent,
        OpenWorld = effect.OpenWorld,
    };
}
