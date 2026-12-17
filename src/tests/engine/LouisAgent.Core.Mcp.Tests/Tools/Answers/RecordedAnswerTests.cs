using System.Text.Json;
using LouisAgent.Core.Config.Choices;
using LouisAgent.Core.Mcp.Connecting;
using LouisAgent.Core.Mcp.Tests.Servers;
using LouisAgent.Core.Mcp.Tools;
using LouisAgent.Core.Sessions.Replay;
using LouisAgent.Testing.Replay;
using Microsoft.Extensions.AI;
using ModelContextProtocol.Protocol;

namespace LouisAgent.Core.Mcp.Tests.Tools.Answers;

/// <summary>
/// A recorded call is played back with the server switched off, and the model reads the same bytes: an answer, and a
/// failure too. A call that never left is never recorded.
/// </summary>
public class RecordedAnswerTests
{
    /// <summary>The trial the tests record into and replay from.</summary>
    private const string Trial = "r1:a:1/t1";

    private ReplayFolder _folder = null!;
    private MadeUpServer _server = null!;
    private ServerConnection _connection = null!;

    /// <summary>Starts a server, the way to it, and a replay folder.</summary>
    [SetUp]
    public async Task StartAServer()
    {
        _folder = new ReplayFolder();
        _server = await MadeUpServer.StartAsync();
        _connection = _server.Connect();
    }

    /// <summary>Ends the way to it, the server, and the replay folder.</summary>
    [TearDown]
    public async Task StopTheServer()
    {
        await _connection.DisposeAsync();
        await _server.DisposeAsync();
        _folder.Dispose();
    }

    /// <summary>
    /// An answer is played back to the same bytes, of a tool that carries no effect as of a trusted read.
    /// </summary>
    [TestCase(true)]
    [TestCase(false)]
    public async Task AnAnswer_IsPlayedBackToTheSameBytes_WithTheServerOff(bool reads)
    {
        _server.Answers = (_, _) => Task.FromResult(MadeUpServer.Says("né 漢字 <b>\"open\"</b>", "</outside-text>"));

        (string live, string replayed) = await CallTwiceAsync(reads);

        Assert.Multiple(() =>
        {
            Assert.That(live, Does.Contain("outside-text kind=").And.Contain("漢字"));
            Assert.That(replayed, Is.EqualTo(live));
            Assert.That(_server.Calls, Has.Count.EqualTo(1));
        });
    }

    /// <summary>A failure is played back as the same failure, to the same bytes.</summary>
    [Test]
    public async Task AFailure_IsPlayedBackToTheSameBytes_WithTheServerOff()
    {
        CallToolResult failed = MadeUpServer.Says("The motor is stuck.");
        failed.IsError = true;
        _server.Answers = (_, _) => Task.FromResult(failed);

        (string live, string replayed) = await CallTwiceAsync(reads: false);

        Assert.Multiple(() =>
        {
            Assert.That(live, Does.Contain("gate_look"));
            Assert.That(replayed, Is.EqualTo(live));
            Assert.That(_server.Calls, Has.Count.EqualTo(1));
        });
    }

    /// <summary>
    /// A call the host's policy stopped was never an answer, so the recording holds the model's own and no more.
    /// </summary>
    [Test]
    public async Task ACallThatWaitsForAPerson_IsNotRecorded()
    {
        var agent = new AgentOnAServer(ToolOf(reads: false)) { Replay = _folder.Store };

        using (Flow(WebReplayMode.Record, model: false))
            await agent.CallAsync("gate_look");

        Assert.Multiple(() =>
        {
            Assert.That(agent.Requests, Has.Count.EqualTo(1));
            Assert.That(_folder.Answers, Has.Length.EqualTo(1));
            Assert.That(_server.Calls, Is.Empty);
        });
    }

    /// <summary>
    /// What the model reads of a call that is recorded, then of the same one with the server off. The model is played
    /// back too, and its last request, which holds the result, is only found when it is the recorded one.
    /// </summary>
    private async Task<(string Live, string Replayed)> CallTwiceAsync(bool reads)
    {
        var agent = new AgentOnAServer(ToolOf(reads))
        {
            Policy = new RunsAll(),
            Replay = _folder.Store,
        };
        IReadOnlyList<AIContent> live, replayed;
        using (Flow(WebReplayMode.Record, model: false))
            live = await agent.CallAsync("gate_look");

        await _server.StopAsync();
        using (Flow(WebReplayMode.Replay, model: true))
            replayed = await agent.CallAsync("gate_look");
        Assert.That(replayed.OfType<TextContent>().Select(text => text.Text), Does.Contain("done"));
        return (BytesOf(live), BytesOf(replayed));
    }

    /// <summary>The session's replay for the duration of a block.</summary>
    private static IDisposable Flow(WebReplayMode web, bool model) =>
        SessionReplay.Use(new SessionReplay(web, Trial, model));

    /// <summary>
    /// What a provider's client sends of a turn's one result: a plain text as it is, anything else as its JSON.
    /// </summary>
    private static string BytesOf(IReadOnlyList<AIContent> turn)
    {
        object? result = turn.OfType<FunctionResultContent>().Single().Result;
        return result as string ?? JsonSerializer.Serialize(result, AIJsonUtilities.DefaultOptions);
    }

    /// <summary>The server's tool, a trusted read or one that carries no effect.</summary>
    private ServerTool ToolOf(bool reads)
    {
        var tool = new Tool
        {
            Name = "look",
            Annotations = new ToolAnnotations { ReadOnlyHint = reads },
        };
        return new ServerTool("gate", tool, trusted: true, _connection);
    }
}
