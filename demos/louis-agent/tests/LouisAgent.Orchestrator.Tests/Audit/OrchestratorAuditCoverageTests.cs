using LouisAgent.Abstractions.Sessions;
using LouisAgent.Abstractions.Tools;
using LouisAgent.Core.Agent;
using LouisAgent.Core.Audit.Records;
using LouisAgent.Core.Audit.Records.Attribution;
using LouisAgent.Core.Config;
using LouisAgent.Core.Config.Limits;
using LouisAgent.Core.Prompting.Providers;
using LouisAgent.Core.Usage.Records;
using LouisAgent.Orchestrator.Client;
using LouisAgent.Orchestrator.Comms;
using LouisAgent.Orchestrator.Tools;
using LouisAgent.Packs.Triage.Feed;
using LouisAgent.Testing;
using LouisAgent.Testing.Audit;
using Microsoft.Extensions.AI;

namespace LouisAgent.Orchestrator.Tests.Audit;

/// <summary>
/// The orchestrator's record: it triages an error event on its own, with no caller and no policy, so every line names
/// no one and says no policy let the call run, and each call's line carries the id of the error event the triage was
/// for as its cause.
/// </summary>
/// <remarks>
/// The engine is built as the program builds it, with the desk's tools beside no policy, and the triage scope opened
/// with the tags the orchestrator's tools make for it. That the program calls that method is held by no test.
/// </remarks>
public class OrchestratorAuditCoverageTests : HostAuditContract
{
    /// <summary>The id of the error event the triage is for.</summary>
    private const string ErrorEventId = "e8b0b572223d";

    /// <summary>This fixture's own record.</summary>
    private readonly InMemoryAuditSink _sink = new();

    /// <inheritdoc />
    protected override IReadOnlyList<AuditEvent> Lines => [.. _sink.Records, .. _sink.Decisions];

    /// <inheritdoc />
    protected override AuditPrincipal ExpectedPrincipal => AuditPrincipal.Unattributed;

    /// <inheritdoc />
    protected override AuditAuthority ExpectedAuthority => AuditAuthority.NoPolicy;

    /// <inheritdoc />
    protected override Task CallAReadAsync() => TriageCallingAsync(Read);

    /// <inheritdoc />
    protected override Task CallAQuietEffectAsync() => TriageCallingAsync(QuietEffect);

    /// <summary>Every call's line says which error event the triage was for.</summary>
    [Test]
    public async Task EveryCall_CarriesTheErrorEventsId_AsItsCause()
    {
        await CallAReadAsync();
        await CallAQuietEffectAsync();

        var causes = CallLinesOf(Read).Concat(CallLinesOf(QuietEffect)).Select(line => line.Attribution.Cause).ToList();
        Assert.That(causes, Is.Not.Empty.And.All.EqualTo(ErrorEventId));
    }

    /// <summary>
    /// Triages the error event as the program does: its scope open with the triage's tags, the model calling this tool
    /// and then saying it is done.
    /// </summary>
    private async Task TriageCallingAsync(string tool)
    {
        var model = new FakeChatClient(
            _ => new ChatResponse(new ChatMessage(ChatRole.Assistant, [new FunctionCallContent("c1", tool)])),
            _ => new ChatResponse(new ChatMessage(ChatRole.Assistant, "Done.")));
        var engine = AgentEngine.CreateBuilder(new CompositeSkillProvider(), model, TestPaths.Agent(),
            new EngineLimits()).WithToolsets([new HostAuditTools()]).WithAudit(_sink).Build();

        string folder = Directory.CreateTempSubdirectory("orchestrator-audit-").FullName;
        try
        {
            var tools = ToolsOver(folder);
            tools.RunId = "run-20261214-120000";
            using var triage = UsageScope.Begin(UsagePurpose.Triage, host: "orchestrator",
                session: $"triage_{ErrorEventId}", turn: 1, tags: tools.TriageTags(ErrorEventId));
            await engine.ProcessPromptAsync(engine.StartConversation(), "New error event.", CancellationToken.None);
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    /// <summary>The orchestrator's tools over this folder, with a client pointed at nothing.</summary>
    private static ServiceTools ToolsOver(string folder)
    {
        var options = new OrchestratorOptions
        {
            ServiceRoot = folder,
            StateDirectory = Path.Combine(folder, "state"),
            ReplayErrorsDirectory = Path.Combine(folder, "replay"),
            SkillsDirectory = Path.Combine(folder, "Skills"),
        };
        var client = new LouisAgentClient(new HttpClient { BaseAddress = new Uri("http://127.0.0.1:1") }, null);
        return new ServiceTools(options, ChildAccount.Host,
            new JsonLinesErrorFeed(Path.Combine(folder, "errors.jsonl"), options.StateDirectory), client,
            new HashSet<string> { "order-total" }, new CommsLog(Path.Combine(folder, "agent-comms.md")));
    }
}
