using LouisAgent.Abstractions.Guardrails.Frames;
using LouisAgent.Core.Agent;
using LouisAgent.Core.Hosting;
using LouisAgent.Core.Hosting.Builder;
using LouisAgent.Core.Mcp.Tests.Servers;
using LouisAgent.Core.Mcp.Tests.Servers.Resources;
using LouisAgent.Testing;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging;
using static LouisAgent.Core.Mcp.Tests.Hosting.Pictures.GateCamera;

namespace LouisAgent.Core.Mcp.Tests.Hosting.Pictures;

/// <summary>
/// A console host keeps no files, so a text link is read there and a picture's link is told as one that couldn't be
/// kept, in words the model reads, and nothing the host logs holds an address.
/// </summary>
public class ConsoleReadsALinkTests
{
    private const string NotesAddress = "file:///secret/gate-notes.txt";

    private MadeUpServer _gate = null!;

    /// <summary>Starts the camera.</summary>
    [SetUp]
    public async Task StartTheCamera() => _gate = await MadeUpServer.StartAsync();

    /// <summary>Stops it.</summary>
    [TearDown]
    public async Task StopTheCamera() => await _gate.DisposeAsync();

    /// <summary>
    /// A capture gives two links. The text is read, framed, and the picture is not kept: the model is told this host
    /// keeps no files, and holds no picture.
    /// </summary>
    [Test]
    public async Task ATextLink_IsRead_AndAPictureIsToldAsNotKept_WhereNoFilesAreKept()
    {
        var servers = new Dictionary<string, McpServerOptions>
        {
            ["gate"] = Fit(_gate, NotesAddress, MadeUpResources.Address)
        };
        _gate.Reads = (read, _) => Task.FromResult(read.Uri == NotesAddress
            ? MadeUpResources.Text(read.Uri, "The gate is open.")
            : MadeUpResources.Jpeg(read.Uri));
        FakeChatClient model = new(Calls("c1", "gate_look"), TwoReads(), Says("done"));
        await using ServersHost host = ServersHost.Compose(servers, model: model);

        await host.Host.RunAgentAsync(async (AgentHostContext context, CancellationToken stop) =>
        {
            AgentEngine engine = context.Engine;
            await foreach (ChatResponseUpdate _ in engine.StreamPromptAsync(engine.StartConversation(), "look", stop))
            {
            }
        });

        string[] results =
        [
            .. model.Requests[^1].Messages.SelectMany(message => message.Contents)
                .OfType<FunctionResultContent>().Select(result => $"{result.Result}")
        ];
        Assert.Multiple(() =>
        {
            Assert.That(results, Has.Length.EqualTo(3));
            Assert.That(Inside(results[1]), Does.StartWith("The text gate-1 links to (kind: text/plain):")
                .And.Contain("The gate is open."));
            Assert.That(Inside(results[2]), Does.StartWith("It wasn't kept: this host keeps no files"));
            Assert.That(model.Requests.SelectMany(request => request.Messages).SelectMany(message => message.Contents)
                .OfType<DataContent>(), Is.Empty);
            Assert.That(string.Join('\n', Enum.GetValues<LogLevel>().SelectMany(host.Log.LinesFrom)),
                Does.Not.Contain("secret").And.Not.Contain($"{_gate.Address.Port}"));
        });
    }

    /// <summary>The model reading both of the capture's links, one after the other, in one round.</summary>
    private static Func<IList<ChatMessage>, ChatResponse> TwoReads() => _ => new ChatResponse(
        new ChatMessage(ChatRole.Assistant,
        [
            new FunctionCallContent("c2", "gate_read_link", new Dictionary<string, object?> { ["handle"] = "gate-1" }),
            new FunctionCallContent("c3", "gate_read_link", new Dictionary<string, object?> { ["handle"] = "gate-2" })
        ]));

    /// <summary>What a frame holds, or nothing when the text isn't one whole frame.</summary>
    private static string? Inside(string read) =>
        OutsideText.TryReadInside(read, out string? inside) ? inside : null;
}
