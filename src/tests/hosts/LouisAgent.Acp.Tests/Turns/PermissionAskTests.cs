using System.Text.Json;
using LouisAgent.Abstractions.Sessions;
using LouisAgent.Abstractions.Tools;
using LouisAgent.Acp.Config;
using LouisAgent.Core.Config.Limits;
using LouisAgent.Core.Agent;
using LouisAgent.Core.Agent.Approvals;
using LouisAgent.Core.Agent.Tools;
using LouisAgent.Core.Audit.Records.Decisions;
using LouisAgent.Core.Prompting.Providers;
using Microsoft.Extensions.AI;
using DescriptionAttribute = System.ComponentModel.DescriptionAttribute;

namespace LouisAgent.Acp.Tests.Turns;

/// <summary>
/// A call the host's policy asks about is put to Rider through the protocol's own permission request, with three
/// options: allow once, allow this call for the rest of the chat, or reject, and only the first and the last where
/// the call is asked about every time. The call runs only on an allow that was offered, and a cancelled request or an
/// outcome the server doesn't know runs nothing; the prompt then ends as a turn does. Each answer goes on the record
/// through the engine.
/// </summary>
public class PermissionAskTests
{
    /// <summary>The prompt's request id, so its reply can be found.</summary>
    private const int PromptId = 3;

    /// <summary>A destructive tool that keeps the amounts it paid.</summary>
    private sealed class PayTools
    {
        /// <summary>The amounts paid, in order.</summary>
        internal List<int> Paid { get; } = [];

        /// <summary>Pays the amount.</summary>
        [Description("Pays an amount.")]
        [ToolEffect(Destructive = true, Idempotent = false, OpenWorld = true)]
        public string Pay([Description("The amount.")] int amount)
        {
            Paid.Add(amount);
            return $"paid {amount}";
        }
    }

    /// <summary>
    /// Rider is asked with the three options, and the call runs only when the answer allows it; the prompt ends. The
    /// answer goes on the record through the engine, naming the request it answers.
    /// </summary>
    [TestCase("""{"outcome":"selected","optionId":"allow_once"}""", true, DecisionKind.Approved)]
    [TestCase("""{"outcome":"selected","optionId":"allow_always"}""", true, DecisionKind.ApprovedForThisChat)]
    [TestCase("""{"outcome":"selected","optionId":"reject_once"}""", false, DecisionKind.Rejected)]
    [TestCase("""{"outcome":"cancelled"}""", false, DecisionKind.Rejected)]
    [TestCase("""{"outcome":"selected","optionId":"something_new"}""", false, DecisionKind.Rejected)]
    public Task RiderIsAsked_AndTheCallRunsOnlyOnAnAllow(string outcome, bool runs, DecisionKind recorded) =>
        AssertAsksAsync(AskBeforeDestructive.Instance, ["allow_once", "allow_always", "reject_once"], outcome, runs,
            recorded);

    /// <summary>
    /// A call asked about every time gives Rider two options, and an allow for the chat it never offered runs nothing.
    /// </summary>
    [TestCase("""{"outcome":"selected","optionId":"allow_once"}""", true, DecisionKind.Approved)]
    [TestCase("""{"outcome":"selected","optionId":"allow_always"}""", false, DecisionKind.Rejected)]
    [TestCase("""{"outcome":"selected","optionId":"AllowAlways"}""", false, DecisionKind.Rejected)]
    public Task ACallAskedEachTime_OffersTwo_AndNoAllowForTheChat(string outcome, bool runs, DecisionKind recorded) =>
        AssertAsksAsync(new AsksEachTime(), ["allow_once", "reject_once"], outcome, runs, recorded);

    /// <summary>A host's own policy that asks about every tool, every time.</summary>
    private sealed class AsksEachTime : IApprovalPolicy
    {
        /// <summary>The one answer, whatever the tool.</summary>
        public ToolApproval Decide(ToolEffect effect, string tool, TurnIdentity? identity) => ToolApproval.AskEachTime;
    }

    /// <summary>
    /// Plays a prompt that pays 5 under the policy, answers Rider's permission request with the outcome, and checks
    /// what was offered, what ran and what went on the record.
    /// </summary>
    private static async Task AssertAsksAsync(IApprovalPolicy policy, string[] offered, string outcome, bool runs,
        DecisionKind recorded)
    {
        var tools = new PayTools();
        var sink = new InMemoryAuditSink();
        var model = new FakeChatClient(
            _ => new ChatResponse(new ChatMessage(ChatRole.Assistant,
                [new FunctionCallContent("c1", "Pay", new Dictionary<string, object?> { ["amount"] = 5 })])),
            _ => new ChatResponse(new ChatMessage(ChatRole.Assistant, "done")));
        var engine = AgentEngine
            .CreateBuilder(new CompositeSkillProvider(), model, TestPaths.Agent(), new EngineLimits())
            .WithToolsets([tools]).WithApprovals(policy).WithAudit(sink).Build();
        var console = new ScriptedConsole();
        using var stopping = new CancellationTokenSource();
        string folder = Directory.CreateTempSubdirectory("acp-permission-").FullName.Replace('\\', '/');
        try
        {
            var server = new AcpServer(engine, new AcpLimits(), usageInChat: false, console.Input, console.Output);
            var run = Task.Run(() => server.RunAsync(stopping.Token));
            console.Send("""{"jsonrpc":"2.0","id":1,"method":"initialize","params":{"protocolVersion":1}}""");
            await console.LinesAsync(1);
            console.Send($$$"""{"jsonrpc":"2.0","id":2,"method":"session/new","params":{"cwd":"{{{folder}}}"}}""");
            var opened = await console.LinesAsync(2);
            string session = JsonDocument.Parse(opened[1]).RootElement.GetProperty("result")
                .GetProperty("sessionId").GetString()!;
            string body = $$$"""{"sessionId":"{{{session}}}","prompt":[{"type":"text","text":"pay 5"}]}""";
            console.Send($$$"""{"jsonrpc":"2.0","id":{{{PromptId}}},"method":"session/prompt","params":{{{body}}}}""");

            var asked = await LineAsync(console, line => Method(line) == "session/request_permission");
            string askId = asked.GetProperty("id").GetString()!;
            var kinds = asked.GetProperty("params").GetProperty("options").EnumerateArray()
                .Select(option => option.GetProperty("kind").GetString()).ToList();
            console.Send($$$"""{"jsonrpc":"2.0","id":"{{{askId}}}","result":{"outcome":{{{outcome}}}}}""");
            var ended = await LineAsync(console, line => IsPromptReply(line));
            await stopping.CancelAsync();
            console.End();
            await Task.WhenAny(run, Task.Delay(TimeSpan.FromSeconds(10)));

            string? request = sink.Decisions.FirstOrDefault(line => line.Decided == DecisionKind.Asked)?.Request;
            Assert.Multiple(() =>
            {
                Assert.That(kinds, Is.EqualTo(offered));
                Assert.That(asked.GetProperty("params").GetProperty("toolCall").GetProperty("toolCallId").GetString(),
                    Is.EqualTo("c1"));
                Assert.That(tools.Paid, runs ? Is.EqualTo(new[] { 5 }) : Is.Empty);
                Assert.That(ended.GetProperty("result").GetProperty("stopReason").GetString(), Is.EqualTo("end_turn"));
                Assert.That(sink.Decisions.Select(line => (line.Decided, line.Request)),
                    Is.EqualTo(new[] { (DecisionKind.Asked, request), (recorded, request) }));
            });
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    /// <summary>The first line the server wrote that matches, as JSON; fails after ten seconds.</summary>
    private static async Task<JsonElement> LineAsync(ScriptedConsole console, Func<JsonElement, bool> matches)
    {
        var deadline = DateTime.UtcNow + TimeSpan.FromSeconds(10);
        while (DateTime.UtcNow < deadline)
        {
            foreach (var line in console.Output.Lines)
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
