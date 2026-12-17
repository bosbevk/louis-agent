using LouisAgent.Abstractions.Messages;
using LouisAgent.Core.Audit.Records;
using LouisAgent.Core.Config.Limits;
using LouisAgent.Core.Mcp.Connecting;
using LouisAgent.Core.Mcp.Connecting.Acceptance;
using LouisAgent.Core.Mcp.Messages;
using LouisAgent.Core.Mcp.Messages.Holes.Failures;
using LouisAgent.Core.Mcp.Tests.Servers;
using LouisAgent.Core.Mcp.Tests.Servers.Acceptance;
using LouisAgent.Core.Mcp.Tools;
using LouisAgent.Testing.Logging;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging;
using ModelContextProtocol.Protocol;

namespace LouisAgent.Core.Mcp.Tests.Tools.Endings;

/// <summary>
/// How one call of a tool that acts ended, streamed as a chat's is: what the model read, what was thrown, what the
/// audit says, what a developer can read, and whether the model had its turn after it.
/// </summary>
internal sealed record CallsEnd(
    string Read,
    Exception? Thrown,
    AuditOutcome? Outcome,
    string ForADeveloper,
    bool WentOn)
{
    /// <summary>What the model reads before the words of a failed tool: Microsoft's own line.</summary>
    public const string Opening = "Error: Function failed. Exception: ";

    /// <summary>The tool as the agent calls it.</summary>
    private const string Tool = "gate_turn";

    /// <summary>What the model is told of a call that never left.</summary>
    private static string NotRun
    {
        get
        {
            var notRun = new ToolNotRunHoles(Tool);
            return $"{Opening}{MessageText.Format(McpServersToolMessage.ToolNotRun, notRun)}";
        }
    }

    /// <summary>What the model is told of a call nobody knows the end of.</summary>
    private static string MayHaveRun
    {
        get
        {
            var mayHaveRun = new ToolMayHaveRunHoles(Tool);
            return $"{Opening}{MessageText.Format(McpServersToolMessage.ToolMayHaveRun, mayHaveRun)}";
        }
    }

    /// <summary>What the model is told of a call that wasn't sent, since the server's tools changed.</summary>
    private static string NoLongerAccepted
    {
        get
        {
            var noLongerAccepted = new ToolNoLongerAcceptedHoles(Tool);
            return $"{Opening}{MessageText.Format(McpServersToolMessage.ToolNoLongerAccepted, noLongerAccepted)}";
        }
    }

    /// <summary>
    /// The model calls the server's tool over this connection: a tool that acts unless it says that it only reads, on
    /// the default limits and with every list accepted unless the test says otherwise.
    /// </summary>
    public static async Task<CallsEnd> OfAsync(ServerConnection connection, TurnLimits? turns = null,
        IToolsAcceptance? acceptance = null, bool reads = false)
    {
        var log = new KeptLog();
        var turn = new Tool
        {
            Name = "turn",
            Annotations = new ToolAnnotations { ReadOnlyHint = reads },
        };
        var tool = new ServerTool("gate", turn, trusted: true, connection, acceptance ?? new AcceptsEveryList(),
            turns ?? new TurnLimits(), log);
        var agent = new AgentOnAServer(tool) { Policy = new RunsAll() };

        // Windows takes two seconds to say that nobody listens, and the SDK asks for the rest of an answer five times.
        IReadOnlyList<AIContent> said = await agent.CallAsync(Tool).WaitAsync(HeldRequests.Patience * 3);

        FunctionResultContent result = said.OfType<FunctionResultContent>().Single();
        return new CallsEnd($"{agent.Read?.Result}", result.Exception, agent.Audit.Records.LastOrDefault()?.Outcome,
            string.Join('\n', log.LinesFrom(LogLevel.Debug)),
            said.OfType<TextContent>().Any(text => text.Text == "done"));
    }

    /// <summary>
    /// The model was told that the tool did not run, in words that hold nothing else, and the audit says it failed.
    /// </summary>
    public void AssertNeverRan() => AssertIs(NotRun, AuditOutcome.Failed);

    /// <summary>
    /// The model was told that the call wasn't sent and not to make it again, in words that hold nothing else, and the
    /// audit says it failed.
    /// </summary>
    public void AssertNoLongerAccepted() => AssertIs(NoLongerAccepted, AuditOutcome.Failed);

    /// <summary>
    /// The model was told that nobody knows whether it ran, in words that hold nothing else, and so says the audit.
    /// </summary>
    public void AssertMayHaveRun() => AssertIs(MayHaveRun, AuditOutcome.Unknown);

    /// <summary>It failed, told in exactly these words, with this in the audit, and the turn went on.</summary>
    private void AssertIs(string told, AuditOutcome outcome) => Assert.Multiple(() =>
    {
        Assert.That(Read, Is.EqualTo(told));
        Assert.That(Thrown, Is.Not.Null);
        Assert.That(Outcome, Is.EqualTo(outcome));
        Assert.That(WentOn, Is.True, "the turn goes on to its end");
    });
}
