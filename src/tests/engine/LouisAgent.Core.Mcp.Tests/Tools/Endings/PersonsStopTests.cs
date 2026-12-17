using LouisAgent.Core.Audit.Records;
using LouisAgent.Core.Config.Limits;
using LouisAgent.Core.Mcp.Connecting;
using LouisAgent.Core.Mcp.Tests.Servers;
using LouisAgent.Core.Mcp.Tests.Servers.Acceptance;
using LouisAgent.Core.Mcp.Tools;
using LouisAgent.Testing.Logging;
using Microsoft.Extensions.AI;
using ModelContextProtocol.Protocol;

namespace LouisAgent.Core.Mcp.Tests.Tools.Endings;

/// <summary>
/// A person who stops the turn is stopped, and told of no failure, also when one came in the same moment. The audit
/// says that nobody knows what the tool did.
/// </summary>
public class PersonsStopTests
{
    private MadeUpServer _server = null!;
    private ServerConnection _connection = null!;
    private ServerTool _tool = null!;

    /// <summary>Starts a server, and the tool of it that acts.</summary>
    [SetUp]
    public async Task StartAServer()
    {
        _server = await MadeUpServer.StartAsync();
        _connection = _server.Connect();
        _tool = new ServerTool("gate", new Tool { Name = "turn" }, trusted: true, _connection,
            new AcceptsEveryList(), new TurnLimits(), new KeptLog());
    }

    /// <summary>Ends the way to it, then the server.</summary>
    [TearDown]
    public async Task StopTheServer()
    {
        await _connection.DisposeAsync();
        await _server.DisposeAsync();
    }

    /// <summary>A stop in a streamed turn ends the turn as a stop, and the server's tool with it.</summary>
    [Test]
    public async Task AStop_StaysAStop_AndReachesTheServer()
    {
        var came = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var stopped = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        _server.Answers = async (_, stop) =>
        {
            came.TrySetResult();
            // An endless wait ends only by the stop, so the stop is noted as the wait ends.
            try
            {
                await Task.Delay(Timeout.Infinite, stop);
            }
            finally
            {
                stopped.TrySetResult();
            }

            return MadeUpServer.Says("never");
        };
        var agent = new AgentOnAServer(_tool) { Policy = new RunsAll() };
        using var person = new CancellationTokenSource();

        Task<IReadOnlyList<AIContent>> turn = agent.CallAsync("gate_turn", stop: person.Token);
        await came.Task.WaitAsync(HeldRequests.Patience);
        await person.CancelAsync();

        Assert.Multiple(() =>
        {
            Assert.That(async () => await turn.WaitAsync(HeldRequests.Patience),
                Throws.InstanceOf<OperationCanceledException>());
            Assert.That(async () => await stopped.Task.WaitAsync(HeldRequests.Patience), Throws.Nothing);
            Assert.That(agent.Audit.Records.LastOrDefault()?.Outcome, Is.EqualTo(AuditOutcome.Unknown));
        });
    }

    /// <summary>A failure that comes in the very moment of the stop isn't told as one.</summary>
    [Test]
    public async Task AStop_WinsOverAFailure_OfTheSameMoment()
    {
        using var person = new CancellationTokenSource();
        var arguments = new AIFunctionArguments { ["to"] = new FailsAsItStops(person) };

        Assert.That(async () => await _tool.InvokeAsync(arguments, person.Token),
            Throws.InstanceOf<OperationCanceledException>());
        Assert.That(_server.Calls, Is.Empty);
    }

    /// <summary>An argument that can't be written, and whose writing is the moment the person stops.</summary>
    private sealed class FailsAsItStops(CancellationTokenSource person)
    {
        /// <summary>Stops the turn, then fails.</summary>
        public string Angle
        {
            get
            {
                person.Cancel();
                throw new InvalidOperationException("no angle");
            }
        }
    }
}
