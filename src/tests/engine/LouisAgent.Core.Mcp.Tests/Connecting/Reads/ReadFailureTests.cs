using LouisAgent.Abstractions.Packs.Files;
using LouisAgent.Core.Config.Limits;
using LouisAgent.Core.Mcp.Connecting;
using LouisAgent.Core.Mcp.Links;
using LouisAgent.Core.Mcp.Tests.Hosting.Pictures;
using LouisAgent.Core.Mcp.Tests.Servers;
using LouisAgent.Core.Mcp.Tests.Servers.Acceptance;
using LouisAgent.Core.Mcp.Tests.Servers.Resources;
using LouisAgent.Core.Mcp.Tests.Tools;
using LouisAgent.Core.Mcp.Tools;
using LouisAgent.Testing.Logging;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using ModelContextProtocol;
using ModelContextProtocol.Protocol;

namespace LouisAgent.Core.Mcp.Tests.Connecting.Reads;

/// <summary>
/// A read that ended some way nobody can name is told as one that gave nothing and may be made again, never as a call
/// that may have run, and never in the words the server or the SDK gave. A call of a server's own tool still is.
/// </summary>
public class ReadFailureTests
{
    /// <summary>A text only the failure's own message holds.</summary>
    private const string Marker = "marker-from-the-failure";

    /// <summary>The failures a read can end in that none of our own endings names.</summary>
    private static IEnumerable<Exception> Unnamed() =>
    [
        new McpException(Marker),
        new HttpRequestException(Marker),
    ];

    /// <summary>
    /// Told that the cause isn't known and that a read may be made once more; there is nothing to check, so no word
    /// about it having run, and none of the failure's own.
    /// </summary>
    [TestCaseSource(nameof(Unnamed))]
    public void AnUnnamedEnding_IsToldAsAReadThatMayBeMadeAgain(Exception failure)
    {
        Exception told = ServerToolFailure.OfRead(failure, "gate_read_link", "gate");

        Assert.Multiple(() =>
        {
            Assert.That(told.Message, Is.EqualTo("""
                                                 gate_read_link gave no result and the cause isn't known, so nothing was read. A read changes nothing, so it may be made once more if that could help; if it fails again, tell the person.
                                                 """));
            Assert.That(told.Message, Does.Not.Contain("may or may not have run").And.Not.Contain(Marker));
        });
    }

    /// <summary>
    /// A server whose "not found" writes the link's address into its error leaves that address in no line of the log,
    /// at any level, and the failure is still logged.
    /// </summary>
    [TestCase(McpErrorCode.InvalidParams)]
    [TestCase(McpErrorCode.InternalError)]
    public async Task AServerErrorThatWritesTheAddress_LeavesItInNoLogLine(McpErrorCode code)
    {
        await using MadeUpServer server = await MadeUpServer.StartAsync();
        await using ServerConnection connection = server.Connect();
        server.Answers = (_, _) => Task.FromResult(GateCamera.Linking(MadeUpResources.Address));
        server.Reads = MadeUpResources.NothingThere(code, $"nothing at {MadeUpResources.Address}");
        var log = new KeptLog();
        var limits = new McpServerLimits();
        var acceptance = new AcceptsEveryList();
        var book = new ServerLinkBook("gate", limits, TimeProvider.System);
        var look = new ServerTool("gate", new Tool { Name = "look" }, trusted: true, connection, acceptance,
            new TurnLimits(), NullLogger.Instance)
        { Links = book };
        var reader = new LinkReader("gate", book, connection, acceptance, limits, trusted: true,
            NoSessionFiles.Instance, log);
        var agent = new AgentOnAServer(look, reader) { Policy = new RunsAll() };

        await agent.CallEachAsync([
            [new AgentOnAServer.ToolCall("gate_look")],
            [new AgentOnAServer.ToolCall("gate_read_link", """{"handle":"gate-1"}""")]
        ]);

        IReadOnlyList<string> lines = log.LinesFrom(LogLevel.Trace);
        Assert.Multiple(() =>
        {
            Assert.That(lines, Is.Not.Empty, "the failure is logged");
            Assert.That(string.Join('\n', lines), Does.Not.Contain("secret").And.Not.Contain($"{server.Address.Port}"));
        });
    }

    /// <summary>A call of a server's own tool that ended the same way may still have run, as it always has.</summary>
    [TestCaseSource(nameof(Unnamed))]
    public void ACallOfAnUnnamedEnding_MayStillHaveRun(Exception failure) =>
        Assert.That(ServerToolFailure.Of(failure, "gate_look").Message, Does.Contain("may or may not have run"));
}
