using System.Text.Json;
using LouisAgent.Abstractions.Sessions;
using LouisAgent.Acp.Config;
using LouisAgent.Acp.Protocol.Permissions;
using LouisAgent.Choices;
using LouisAgent.Core.Agent;
using LouisAgent.Core.Agent.Approvals;
using LouisAgent.Core.Audit.Records;
using LouisAgent.Core.Audit.Records.Attribution;
using LouisAgent.Core.Config.Limits;
using LouisAgent.Core.Prompting.Providers;
using Microsoft.Extensions.AI;

namespace LouisAgent.Acp.Tests.Audit;

/// <summary>
/// The ACP server's record, through the protocol Rider speaks: each prompt's turn, and each answer given on Rider's
/// permission card, names the person at this machine, by the operating-system account the server runs as.
/// </summary>
public class AcpAuditCoverageTests : AskingHostAuditContract
{
    /// <summary>The prompt's request id, so its reply can be found.</summary>
    private const int PromptId = 3;

    /// <summary>How long the server has to write a line the test waits for.</summary>
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(10);

    /// <summary>This fixture's own record.</summary>
    private readonly InMemoryAuditSink _sink = new();

    /// <inheritdoc />
    protected override IReadOnlyList<AuditEvent> Lines => [.. _sink.Records, .. _sink.Decisions];

    /// <inheritdoc />
    protected override AuditPrincipal ExpectedPrincipal { get; } =
        new(PrincipalKind.PersonAtThisMachine, Environment.UserName);

    /// <inheritdoc />
    protected override AuditAuthority ExpectedAuthority { get; } =
        AuditAuthority.OfPolicy(nameof(AskBeforeDestructive));

    /// <inheritdoc />
    protected override Task CallAReadAsync() => PromptCallingAsync(Read, answer: null);

    /// <inheritdoc />
    protected override Task CallAQuietEffectAsync() => PromptCallingAsync(QuietEffect, answer: null);

    /// <inheritdoc />
    protected override Task CallAnAskedEffectAsync(bool approve) =>
        PromptCallingAsync(AskedEffect, approve ? PermissionKind.AllowOnce : PermissionKind.RejectOnce);

    /// <summary>
    /// Opens a session on the server as Rider does and sends one prompt, its model calling this tool and then done;
    /// when the call is put on a permission card, Rider answers it with this option. Rider then closes the pipe.
    /// </summary>
    private async Task PromptCallingAsync(string tool, PermissionKind? answer)
    {
        var console = new ScriptedConsole();
        var folder = Directory.CreateTempSubdirectory("acp-audit-");
        try
        {
            var server = new AcpServer(EngineCalling(tool), new AcpLimits(), usageInChat: false, console.Input,
                console.Output);
            var run = Task.Run(() => server.RunAsync());
            string session = await OpenSessionAsync(console, folder.FullName.Replace('\\', '/'));
            string body = $$$"""{"sessionId":"{{{session}}}","prompt":[{"type":"text","text":"See to the desk."}]}""";
            console.Send($$$"""{"jsonrpc":"2.0","id":{{{PromptId}}},"method":"session/prompt","params":{{{body}}}}""");
            if (answer is { } option) await AnswerTheCardAsync(console, option);

            await LineAsync(console, IsPromptReply);
            console.End();
            await run.WaitAsync(Patience);
        }
        finally
        {
            folder.Delete(recursive: true);
        }
    }

    /// <summary>Starts the protocol and opens a session working in this folder, and gives back its id.</summary>
    private static async Task<string> OpenSessionAsync(ScriptedConsole console, string folder)
    {
        console.Send("""{"jsonrpc":"2.0","id":1,"method":"initialize","params":{"protocolVersion":1}}""");
        await console.LinesAsync(1);
        console.Send($$$"""{"jsonrpc":"2.0","id":2,"method":"session/new","params":{"cwd":"{{{folder}}}"}}""");
        var opened = await console.LinesAsync(2);
        return JsonDocument.Parse(opened[1]).RootElement.GetProperty("result").GetProperty("sessionId").GetString()!;
    }

    /// <summary>Waits for the permission card the call brings, and answers it with this option as Rider does.</summary>
    private static async Task AnswerTheCardAsync(ScriptedConsole console, PermissionKind option)
    {
        var card = await LineAsync(console, line => Method(line) == "session/request_permission");
        string cardId = card.GetProperty("id").GetString()!;
        string outcome = $$$"""{"outcome":"selected","optionId":"{{{option.Wire()}}}"}""";
        console.Send($$$"""{"jsonrpc":"2.0","id":"{{{cardId}}}","result":{"outcome":{{{outcome}}}}}""");
    }

    /// <summary>
    /// An engine as the ACP host builds one with no policy named, auditing to this fixture's sink, its model calling
    /// this tool and then saying it is done.
    /// </summary>
    private AgentEngine EngineCalling(string tool)
    {
        var model = new FakeChatClient(
            _ => new ChatResponse(new ChatMessage(ChatRole.Assistant, [new FunctionCallContent("c1", tool)])),
            _ => new ChatResponse(new ChatMessage(ChatRole.Assistant, "Done.")));
        return AgentEngine.CreateBuilder(new CompositeSkillProvider(), model, TestPaths.Agent(), new EngineLimits())
            .WithToolsets([new HostAuditTools()]).WithApprovals(AskBeforeDestructive.Instance).WithAudit(_sink)
            .Build();
    }

    /// <summary>The first line the server wrote that matches, as JSON; fails when none comes in time.</summary>
    private static async Task<JsonElement> LineAsync(ScriptedConsole console, Func<JsonElement, bool> matches)
    {
        var deadline = DateTime.UtcNow + Patience;
        while (DateTime.UtcNow < deadline)
        {
            foreach (string line in console.Output.Lines)
            {
                var root = JsonDocument.Parse(line).RootElement.Clone();
                if (matches(root)) return root;
            }

            await Task.Delay(10);
        }

        Assert.Fail("the server never wrote the line");
        return default;
    }

    /// <summary>The line's method, when it is a request or a notification.</summary>
    private static string? Method(JsonElement line) =>
        line.TryGetProperty("method", out var method) ? method.GetString() : null;

    /// <summary>The line is the reply to the prompt.</summary>
    private static bool IsPromptReply(JsonElement line) =>
        line.TryGetProperty("id", out var id) && id.ValueKind == JsonValueKind.Number && id.GetInt32() == PromptId &&
        line.TryGetProperty("result", out _);
}
