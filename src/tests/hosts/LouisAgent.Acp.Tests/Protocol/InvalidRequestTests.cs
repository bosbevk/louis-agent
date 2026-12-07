using System.Text.Json;
using LouisAgent.Core.Config.Limits;
using LouisAgent.Acp.Config;
using LouisAgent.Acp.Protocol;
using LouisAgent.Core.Agent;
using LouisAgent.Core.Prompting.Providers;

namespace LouisAgent.Acp.Tests.Protocol;

/// <summary>
/// A line that is JSON but not a request, not an object or without a method that is a string, is answered with
/// JSON-RPC's Invalid Request, -32600, and an id of null, and the server goes on reading. A line with no method is
/// Invalid Request too, never Method not found.
/// </summary>
public class InvalidRequestTests
{
    /// <summary>Each line that can't be a request gets -32600, and the request after it is still answered.</summary>
    [TestCase("[1,2,3]")]
    [TestCase("\"hello\"")]
    [TestCase("""{"jsonrpc":"2.0","id":7,"method":42}""")]
    [TestCase("{}")]
    [TestCase("""{"jsonrpc":"2.0","id":5}""")]
    public async Task ALineThatIsNotARequest_IsAnsweredInvalidRequest_AndTheServerGoesOn(string notARequest)
    {
        var engine = AgentEngine.CreateBuilder(new CompositeSkillProvider(), new FakeChatClient(), TestPaths.Agent(),
                new EngineLimits())
            .WithAudit(InMemoryAuditSink.Shared).Build();
        var console = new ScriptedConsole();
        var server = new AcpServer(engine, new AcpLimits(), usageInChat: false, console.Input, console.Output);
        var run = Task.Run(() => server.RunAsync());

        console.Send(notARequest);
        console.Send("""{"jsonrpc":"2.0","id":1,"method":"initialize","params":{"protocolVersion":1}}""");
        var lines = await console.LinesAsync(2);
        console.End();
        await run.WaitAsync(TimeSpan.FromSeconds(10));

        var error = JsonDocument.Parse(lines[0]).RootElement;
        var initialized = JsonDocument.Parse(lines[1]).RootElement;
        Assert.Multiple(() =>
        {
            Assert.That(error.GetProperty("error").GetProperty("code").GetInt32(),
                Is.EqualTo(JsonRpcErrorCodes.InvalidRequest));
            Assert.That(error.GetProperty("id").ValueKind, Is.EqualTo(JsonValueKind.Null));
            Assert.That(initialized.GetProperty("id").GetInt32(), Is.EqualTo(1), "the server went on reading");
        });
    }
}
