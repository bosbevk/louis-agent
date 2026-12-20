using LouisAgent.Core.Config.Choices;
using LouisAgent.Core.Config.Limits;
using LouisAgent.Core.Mcp.Connecting;
using LouisAgent.Core.Mcp.Connecting.Acceptance;
using LouisAgent.Core.Mcp.Links;
using LouisAgent.Core.Mcp.Tests.Links;
using LouisAgent.Core.Mcp.Tests.Servers;
using LouisAgent.Core.Mcp.Tests.Servers.Acceptance;
using LouisAgent.Core.Mcp.Tests.Servers.Resources;
using LouisAgent.Core.Mcp.Tools;
using LouisAgent.Core.Sessions.Replay;
using LouisAgent.Testing.Replay;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging.Abstractions;
using ModelContextProtocol.Protocol;
using ToolCall = LouisAgent.Core.Mcp.Tests.Tools.AgentOnAServer.ToolCall;

namespace LouisAgent.Core.Mcp.Tests.Tools.Answers;

/// <summary>
/// A recorded read of a link is played back with the server switched off, and the model reads the same bytes. What was
/// recorded holds a picture's words and never its bytes, since the picture went to the chat's files.
/// </summary>
public class RecordedReadTests
{
    /// <summary>The trial the tests record into and replay from.</summary>
    private const string Trial = "r1:a:1/t1";

    private ReplayFolder _folder = null!;
    private MadeUpServer _server = null!;
    private ServerConnection _connection = null!;

    /// <summary>Starts a server whose capture answers with a link, the way to it, and a replay folder.</summary>
    [SetUp]
    public async Task StartAServer()
    {
        _folder = new ReplayFolder();
        _server = await MadeUpServer.StartAsync();
        _connection = _server.Connect();
        _server.Answers = (_, _) => Task.FromResult(new CallToolResult
        {
            Content =
            [
                new ResourceLinkBlock
                {
                    Name = "gate.jpg",
                    MimeType = "image/jpeg",
                    Uri = MadeUpResources.Address
                }
            ]
        });
    }

    /// <summary>Ends the way to it, the server and the replay folder.</summary>
    [TearDown]
    public async Task StopTheServer()
    {
        await _connection.DisposeAsync();
        await _server.DisposeAsync();
        _folder.Dispose();
    }

    /// <summary>
    /// A text and a picture are each read once live, and played back to the same bytes with the server off, which
    /// hears nothing more. A picture's bytes are in no file the recording keeps.
    /// </summary>
    [TestCase(false)]
    [TestCase(true)]
    public async Task ARead_IsPlayedBackToTheSameBytes_WithTheServerOff(bool picture)
    {
        _server.Reads = (read, _) => Task.FromResult(picture
            ? MadeUpResources.Jpeg(read.Uri)
            : MadeUpResources.Text(read.Uri, "The gate is open."));
        AgentOnAServer agent = Recorded(new KeptFiles());

        string live = await TurnAsync(agent, WebReplayMode.Record, model: false);
        await _server.StopAsync();
        string replayed = await TurnAsync(agent, WebReplayMode.Replay, model: true);

        string recorded = string.Concat(_folder.Answers.Select(File.ReadAllText));
        Assert.Multiple(() =>
        {
            Assert.That(live, Does.Contain(picture ? "is kept as the file gate-1" : "The gate is open."));
            Assert.That(replayed, Is.EqualTo(live));
            Assert.That(_server.CountOf(RequestMethods.ResourcesRead), Is.EqualTo(1));
            Assert.That(recorded, Does.Contain("gate_read_link")
                .And.Not.Contain(Convert.ToBase64String(MadeUpResources.JpegBytes.Span)));
        });
    }

    /// <summary>An agent with the capture and the read tool, sharing one book of links, whose calls all run.</summary>
    private AgentOnAServer Recorded(KeptFiles files)
    {
        var limits = new McpServerLimits();
        var acceptance = new AcceptsEveryList();
        var book = new ServerLinkBook("gate", limits, TimeProvider.System);
        var look = new ServerTool("gate", new Tool { Name = "look" }, trusted: true, _connection, acceptance,
            new TurnLimits(), NullLogger.Instance)
        { Links = book };
        var reader = new LinkReader("gate", book, _connection, acceptance, limits, trusted: true, files,
            NullLogger.Instance);
        return new AgentOnAServer(look, reader)
        {
            Policy = new RunsAll(),
            Replay = _folder.Store
        };
    }

    /// <summary>A turn of a capture and a read of its handle, and what the model read of the read.</summary>
    private async Task<string> TurnAsync(AgentOnAServer agent, WebReplayMode web, bool model)
    {
        IReadOnlyList<AIContent> turn;
        using (SessionReplay.Use(new SessionReplay(web, Trial, model)))
            turn = await agent.CallEachAsync([
                [new ToolCall("gate_look")], [new ToolCall("gate_read_link", """{"handle":"gate-1"}""")]
            ]);
        return $"{turn.OfType<FunctionResultContent>().Last().Result}";
    }
}
