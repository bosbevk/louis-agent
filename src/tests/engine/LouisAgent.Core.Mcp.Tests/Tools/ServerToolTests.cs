using System.Collections.Concurrent;
using System.Text.Json;
using LouisAgent.Core.Agent.Tools.Origins;
using LouisAgent.Core.Audit.Records;
using LouisAgent.Core.Mcp.Connecting;
using LouisAgent.Core.Mcp.Tests.Servers;
using LouisAgent.Core.Mcp.Tools;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.AI;
using ModelContextProtocol.Protocol;

namespace LouisAgent.Core.Mcp.Tests.Tools;

/// <summary>
/// A server's tool is one of the agent's own: under its server's name, in the server's words, it sends what the model
/// wrote and hands back what the server said.
/// </summary>
public class ServerToolTests
{
    private MadeUpServer _server = null!;
    private ServerConnection _connection = null!;

    /// <summary>Starts a server, and the way to it.</summary>
    [SetUp]
    public async Task StartAServer()
    {
        _server = await MadeUpServer.StartAsync();
        _connection = _server.Connect();
    }

    /// <summary>Ends the way to it, then the server.</summary>
    [TearDown]
    public async Task StopTheServer()
    {
        await _connection.DisposeAsync();
        await _server.DisposeAsync();
    }

    /// <summary>It has the composed name, and the server's description and schema as they came.</summary>
    [Test]
    public async Task ItHasItsServersName_AndTheServersWords()
    {
        var schema = JsonSerializer.Deserialize<JsonElement>(
            """
            {"type":"object","$comment":"kept",
             "properties":{"to":{"type":"string","description":"Wo hin?","x-note":[1,2]}}}
            """);
        var look = new Tool
        {
            Name = "look",
            Description = "Looks.\r\nThen says.",
            InputSchema = schema
        };
        _server.Lists = _ => new ListToolsResult { Tools = [look] };

        Tool listed = (await _connection.ListAsync(CancellationToken.None)).Single();
        ServerTool tool = ToolOf(listed);

        Assert.Multiple(() =>
        {
            Assert.That(tool.Name, Is.EqualTo("gate_look"));
            Assert.That(tool.Description, Is.EqualTo("Looks.\r\nThen says."));
            Assert.That(JsonElement.DeepEquals(tool.JsonSchema, schema), Is.True, $"{tool.JsonSchema}");
        });
    }

    /// <summary>A tool the server gave no description has an empty one.</summary>
    [Test]
    public void AToolWithoutWords_HasAnEmptyDescription() =>
        Assert.That(ToolOf(new Tool { Name = "look" }), Has.Property("Description").EqualTo("")
            .And.Property("Name").EqualTo("gate_look"));

    /// <summary>In the engine it still says which server it came from, with all the engine puts around it.</summary>
    [Test]
    public void InTheEngine_ItSaysWhereItCameFrom()
    {
        var agent = new AgentOnAServer(ToolOf(new Tool { Name = "look" }));

        var origins = agent.Build(new FakeChatClient()).Tools.ToDictionary(tool => tool.Name, ToolOrigin.Of);

        Assert.Multiple(() =>
        {
            Assert.That(origins.GetValueOrDefault("gate_look"), Is.EqualTo(new ToolOrigin("gate")));
            Assert.That(origins.GetValueOrDefault("GetToday"), Is.Null, "one of ours came from nowhere else");
        });
    }

    /// <summary>What the model wrote arrives as it wrote it, each number to the digit.</summary>
    [Test]
    public async Task TheArguments_ArriveAsTheModelWroteThem()
    {
        const string written =
            """
            {"whole":9007199254740993,"exact":1.10,"big":1e3,"flag":false,"none":null,
             "words":"né 漢字 😀 <b>\"q\"</b>\n",
             "nested":{"list":[1,null,{"deep":""}],"empty":{}},"never declared":"kept"}
            """;
        var agent = new AgentOnAServer(TrustedRead("look"));

        await agent.CallAsync("gate_look", written);

        var expected = JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(written)!;
        var arrived = _server.Calls.Single().Arguments!;
        Assert.Multiple(() =>
        {
            Assert.That(_server.Calls.Single().Name, Is.EqualTo("look"), "the server's own name for it");
            Assert.That(arrived.Keys, Is.EquivalentTo(expected.Keys));
            foreach ((string name, JsonElement value) in expected)
                Assert.That(JsonElement.DeepEquals(arrived[name], value), Is.True, $"{name}: {arrived[name]}");
            foreach (string number in new[] { "whole", "exact", "big" })
                Assert.That(arrived[number].GetRawText(), Is.EqualTo(expected[number].GetRawText()));
        });
    }

    /// <summary>
    /// What the server answered comes back framed for the model, as a JSON text, which is how .NET's own functions hand
    /// theirs back.
    /// </summary>
    [Test]
    public async Task TheServersAnswer_ComesBackFramed_AsAJsonText()
    {
        CallToolResult said = MadeUpServer.Says("The gate is open.", "A car waits.");
        _server.Answers = (_, _) => Task.FromResult(said);

        object? answer = await TrustedRead("look").InvokeAsync();

        Assert.Multiple(() =>
        {
            Assert.That((answer as JsonElement?)?.ValueKind, Is.EqualTo(JsonValueKind.String));
            Assert.That($"{answer}", Is.EqualTo(ServerToolAnswer.Of(said, "gate_look").Text));
        });
    }

    /// <summary>
    /// A tool that says it failed is a failure and never an answer, named for what the agent called, and the record of
    /// one that acts says nobody knows what it did.
    /// </summary>
    [Test]
    public async Task AToolThatSaysItFailed_IsAFailure()
    {
        CallToolResult failed = MadeUpServer.Says("The motor is stuck.");
        failed.IsError = true;
        _server.Answers = (_, _) => Task.FromResult(failed);
        var agent = new AgentOnAServer(ToolOf(new Tool { Name = "turn" })) { Policy = new RunsAll() };

        IReadOnlyList<AIContent> turn = await agent.CallAsync("gate_turn");

        var result = turn.OfType<FunctionResultContent>().Single();
        Assert.Multiple(() =>
        {
            Assert.That(result.Exception,
                Is.InstanceOf<InvalidOperationException>().With.Message.Contains("gate_turn"));
            Assert.That(agent.Audit.Records.Last().Outcome, Is.EqualTo(AuditOutcome.Unknown));
            Assert.That(turn.OfType<TextContent>().Select(text => text.Text), Does.Contain("done"), "the turn goes on");
        });
    }

    /// <summary>
    /// An argument that travels as a header too still does on a client that was opened after the first was lost, since
    /// every client lists before it calls.
    /// </summary>
    [Test]
    public async Task AnArgumentThatTravelsAsAHeader_StillDoes_AfterAReconnect()
    {
        var schema = JsonSerializer.Deserialize<JsonElement>(
            """
            {"type":"object","properties":{"to":{"type":"string","x-mcp-header":"To"}}}
            """);
        var look = new Tool
        {
            Name = "look",
            InputSchema = schema
        };
        _server.Lists = _ => new ListToolsResult { Tools = [look] };
        var travelled = new ConcurrentQueue<string?>();
        bool isBroken = false;
        _server.StepsIn = (context, next) =>
        {
            if (MadeUpServer.AsksOf(context) != RequestMethods.ToolsCall) return next(context);

            travelled.Enqueue(context.Request.Headers["Mcp-Param-To"]);
            if (!isBroken) return next(context);

            isBroken = false;
            context.Response.StatusCode = StatusCodes.Status500InternalServerError;
            return Task.CompletedTask;
        };
        ServerTool tool = ToolOf(look);
        var left = new AIFunctionArguments { ["to"] = "left" };

        await tool.InvokeAsync(left);
        isBroken = true;
        Assert.That(async () => await tool.InvokeAsync(left), Throws.InstanceOf<HttpRequestException>());
        await tool.InvokeAsync(left);

        Assert.Multiple(() =>
        {
            Assert.That(travelled, Is.EqualTo(new[] { "left", "left", "left" }));
            Assert.That(_server.CountOf(RequestMethods.ServerDiscover), Is.EqualTo(2), "the lost client was replaced");
        });
    }

    /// <summary>A tool that only reads, of a trusted server.</summary>
    private ServerTool TrustedRead(string name)
    {
        var reads = new ToolAnnotations { ReadOnlyHint = true };
        var tool = new Tool
        {
            Name = name,
            Annotations = reads
        };
        return ToolOf(tool);
    }

    /// <summary>The server's tool, as the agent has it.</summary>
    private ServerTool ToolOf(Tool tool) => new("gate", tool, trusted: true, _connection);
}
