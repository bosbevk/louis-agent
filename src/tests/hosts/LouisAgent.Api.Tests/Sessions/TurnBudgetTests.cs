using System.Net.Http.Json;
using LouisAgent.Api.Config.Limits;
using LouisAgent.Core.Config.Limits;
using LouisAgent.Core.Sessions.SubSessions;
using System.Text.Json;
using LouisAgent.Abstractions.Messages;
using LouisAgent.Api.Endpoints.Routing;
using LouisAgent.Api.Messages;
using LouisAgent.Api.Sessions;
using LouisAgent.Api.Testing;
using LouisAgent.Choices;
using LouisAgent.Core.Agent;
using LouisAgent.Core.Agent.Toolsets;
using LouisAgent.Core.Prompting.Providers;
using LouisAgent.Core.Usage.Budgets;
using LouisAgent.Core.Usage.Records;
using LouisAgent.SessionStream;
using LouisAgent.SessionStream.Wire.Replies;
using LouisAgent.SessionStream.Wire.Requests;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;

namespace LouisAgent.Api.Tests.Sessions;

/// <summary>
/// A turn over its budget: the API puts the budgets' check on the turn, so a request at a limit is never
/// sent, and the turn ends with <c>budget_error</c> in our words: a day's or a month's says when it opens again, a
/// chat's that it can answer no more.
/// </summary>
public class TurnBudgetTests
{
    /// <summary>A day's budget, at its limit until midnight.</summary>
    private static readonly BudgetReached VisitorDay =
        new("visitor-day", 0.52m, 0.50m, new DateTimeOffset(2026, 12, 1, 0, 0, 0, TimeSpan.Zero));

    /// <summary>A chat's budget at its limit, which doesn't open again.</summary>
    private static readonly BudgetReached ChatCap = new("chat-cap", 0.11m, 0.10m, null);

    /// <summary>A check that stops every request at the budget given.</summary>
    private sealed class StopsAt(BudgetReached reached) : IBudgetCheck
    {
        /// <summary>Stop, always.</summary>
        public ValueTask<BudgetVerdict> BeforeAsync(UsageScope scope, CancellationToken cancellationToken) =>
            ValueTask.FromResult(new BudgetVerdict(reached, []));
    }

    /// <summary>Streams one turn under the check given, and hands back the stream's data.</summary>
    private static async Task<string> TurnAsync(FakeChatClient model, IBudgetCheck check, UsageTags? tags = null)
    {
        var engine = AgentEngine
            .CreateBuilder(new CompositeSkillProvider(), model, TestPaths.Agent(), new EngineLimits())
            .WithToolsets([]).WithUsage(new ListUsageSink()).WithAudit(InMemoryAuditSink.Shared).Build();
        var session = new AgentSession("sess_budget", engine, [TestToolset.Web.Wire()], 0, tags ?? UsageTags.None,
            new SubSessionRegistry(new DelegationLimits()), new ApiLimits());
        Assert.That(session.TryStartTurn(CancellationToken.None, out var turn), Is.True);

        var written = new List<string>();
        await foreach (var item in TurnStream.StreamTurnAsync(engine, session, "Hallo?", turn, check: check))
            written.Add(item.Data ?? "");
        return string.Join("\n", written);
    }

    /// <summary>A day's budget at its limit ends the turn, says when it opens again, and sends nothing.</summary>
    [Test]
    public async Task ADaysBudgetAtItsLimit_EndsTheTurn_SayingWhenItOpens()
    {
        var model = new FakeChatClient(_ => new ChatResponse(new ChatMessage(ChatRole.Assistant, "never")));

        string stream = await TurnAsync(model, new StopsAt(VisitorDay));

        Assert.Multiple(() =>
        {
            Assert.That(stream, Does.Contain($"\"type\":\"{StreamErrorKind.Budget.Wire()}\""));
            Assert.That(stream, Does.Contain("2026-12-01 00:00 UTC"));
            Assert.That(model.Requests, Is.Empty, "the model was never asked");
        });
    }

    /// <summary>A chat's budget at its limit says this chat can answer no more.</summary>
    [Test]
    public async Task AChatsBudgetAtItsLimit_SaysThisChatIsDone()
    {
        var model = new FakeChatClient(_ => new ChatResponse(new ChatMessage(ChatRole.Assistant, "never")));

        string stream = await TurnAsync(model, new StopsAt(ChatCap));

        Assert.That(stream, Does.Contain(MessageText.Format(ApiUserText.BudgetReachedInThisChat)));
    }

    /// <summary>A chat's budget at its limit that asks to go on.</summary>
    private static readonly BudgetReached AskCap = new("chat-cap", 0.11m, 0.10m, null, Asks: true);

    /// <summary>
    /// An ask budget's stop in a visitor's chat streams its own kind and says the site's owner was asked.
    /// </summary>
    [Test]
    public async Task AnAskBudget_InAVisitorsChat_SaysTheOwnerWasAsked()
    {
        var model = new FakeChatClient(_ => new ChatResponse(new ChatMessage(ChatRole.Assistant, "never")));
        var visitors = new UsageTags(null, null, OpenDoor.LedgerService);

        string stream = await TurnAsync(model, new StopsAt(AskCap), visitors);

        Assert.Multiple(() =>
        {
            Assert.That(stream, Does.Contain($"\"type\":\"{StreamErrorKind.BudgetAsk.Wire()}\""));
            // The words are JSON on the stream, so their line break travels as \n.
            Assert.That(stream,
                Does.Contain(MessageText.Format(ApiUserText.BudgetAskedTheOwner).ReplaceLineEndings("\\n")));
            Assert.That(model.Requests, Is.Empty);
        });
    }

    /// <summary>An ask budget's stop in the owner's own chat says they can go on here.</summary>
    [Test]
    public async Task AnAskBudget_InTheOwnersChat_SaysTheyCanGoOn()
    {
        var model = new FakeChatClient(_ => new ChatResponse(new ChatMessage(ChatRole.Assistant, "never")));

        string stream = await TurnAsync(model, new StopsAt(AskCap));

        Assert.Multiple(() =>
        {
            Assert.That(stream, Does.Contain($"\"type\":\"{StreamErrorKind.BudgetAsk.Wire()}\""));
            Assert.That(stream, Does.Contain(MessageText.Format(ApiUserText.BudgetGoOnHere)));
        });
    }

    /// <summary>
    /// The turn's tags are the one value both the budgets and the ledger read: a chat opened with yesterday's visitor
    /// tag, run with today's, is checked under today's and its request is written under today's.
    /// </summary>
    [Test]
    public async Task TheTurnsTags_AreWhatTheCheckAndTheLedgerRead()
    {
        var model = new FakeChatClient(_ => new ChatResponse(new ChatMessage(ChatRole.Assistant, "Hallo")));
        var ledger = new ListUsageSink();
        var engine = AgentEngine
            .CreateBuilder(new CompositeSkillProvider(), model, TestPaths.Agent(), new EngineLimits())
            .WithToolsets([]).WithUsage(ledger).WithAudit(InMemoryAuditSink.Shared).Build();
        var opened = new UsageTags(null, null, OpenDoor.LedgerService, Visitor: "yesterday");
        var session = new AgentSession("sess_visitor", engine, [TestToolset.Web.Wire()], 0, opened,
            new SubSessionRegistry(new DelegationLimits()), new ApiLimits());
        Assert.That(session.TryStartTurn(CancellationToken.None, out var turn), Is.True);
        var check = new SeesTheVisitor();

        await foreach (var _ in TurnStream.StreamTurnAsync(engine, session, "Hallo?", turn, check: check,
                           tags: opened with { Visitor = "today" }))
        {
        }

        Assert.Multiple(() =>
        {
            Assert.That(check.Seen, Is.Not.Empty.And.All.EqualTo("today"), "the budgets' lookups");
            Assert.That(ledger.Records.Select(record => record.Visitor), Is.Not.Empty.And.All.EqualTo("today"),
                "the ledger's writes");
        });
    }

    /// <summary>A check that lets every request go, keeping the visitor tag each one was asked under.</summary>
    private sealed class SeesTheVisitor : IBudgetCheck
    {
        /// <summary>The visitor tag of each request asked about.</summary>
        public List<string?> Seen { get; } = [];

        /// <summary>Go, after noting the visitor.</summary>
        public ValueTask<BudgetVerdict> BeforeAsync(UsageScope scope, CancellationToken cancellationToken)
        {
            Seen.Add(scope.Tags.Visitor);
            return ValueTask.FromResult(BudgetVerdict.Go);
        }
    }

    /// <summary>A check that warns once, at the first request, with the warning given, then lets all go.</summary>
    private sealed class WarnsOnce(BudgetWarning warning) : IBudgetCheck
    {
        private bool _warned;

        /// <summary>The warning the first time, then go.</summary>
        public ValueTask<BudgetVerdict> BeforeAsync(UsageScope scope, CancellationToken cancellationToken)
        {
            var verdict = _warned ? BudgetVerdict.Go : new BudgetVerdict(null, [warning]);
            _warned = true;
            return ValueTask.FromResult(verdict);
        }
    }

    /// <summary>A warning the visitor is to see is sent in the turn, in our words, and the answer goes on.</summary>
    [Test]
    public async Task AWarningTheVisitorSees_IsSent_AndTheAnswerGoesOn()
    {
        var model = new FakeChatClient(_ => new ChatResponse(new ChatMessage(ChatRole.Assistant, "Hallo terug")));
        var chatAt80 = new BudgetWarning("chat-cap", 0.8m, 0.084m, 0.10m, ToTheVisitor: true);

        string stream = await TurnAsync(model, new WarnsOnce(chatAt80));

        Assert.Multiple(() =>
        {
            Assert.That(stream, Does.Contain("\"type\":\"budget_warning\""));
            Assert.That(stream, Does.Contain("This chat has used 80% of its spending limit."));
            Assert.That(stream, Does.Contain("Hallo terug"));
        });
    }

    /// <summary>A day's warning that is the visitor's speaks of today.</summary>
    [Test]
    public async Task AVisitorsDayWarning_SpeaksOfToday()
    {
        var model = new FakeChatClient(_ => new ChatResponse(new ChatMessage(ChatRole.Assistant, "Hallo terug")));
        var dayAt80 = new BudgetWarning("visitor-day", 0.8m, 0.41m, 0.50m, ToTheVisitor: true,
            OpensAt: new DateTimeOffset(2026, 12, 1, 0, 0, 0, TimeSpan.Zero));

        string stream = await TurnAsync(model, new WarnsOnce(dayAt80));

        Assert.That(stream, Does.Contain("You've used 80% of today's spending limit."));
    }

    /// <summary>A warning that is the admin's, on everyone's month, isn't sent to the chat.</summary>
    [Test]
    public async Task AnAdminsWarning_IsNotSentToTheChat()
    {
        var model = new FakeChatClient(_ => new ChatResponse(new ChatMessage(ChatRole.Assistant, "Hallo terug")));
        var monthAt40 = new BudgetWarning("month", 0.4m, 0.45m, 1.00m, ToTheVisitor: false);

        string stream = await TurnAsync(model, new WarnsOnce(monthAt40));

        Assert.That(stream, Does.Not.Contain("budget_warning"));
    }

    /// <summary>
    /// A site that takes the budgets has its message route put their check on every turn, so the model is never asked
    /// once a budget is reached.
    /// </summary>
    [Test]
    public async Task TheMessageRoute_PutsTheSitesCheckOnTheTurn()
    {
        var model = new FakeChatClient(_ => new ChatResponse(new ChatMessage(ChatRole.Assistant, "never")));
        await using var app = ApiTestHost.Build(model: model,
            services: (builder, _) => builder.Services.AddSingleton<IBudgetCheck>(new StopsAt(ChatCap)));
        await app.StartAsync();
        var client = app.GetTestClient();

        var open = new CreateSessionRequest(null, null, null, [TestToolset.Files.Wire()]);
        using var opened = await client.PostAsJsonAsync("/v1/sessions", open, SessionJson.SnakeCase);
        using var body = JsonDocument.Parse(await opened.Content.ReadAsStringAsync());
        string id = body.RootElement.GetProperty("session_id").GetString()!;
        var hello = new SendMessageRequest("Hallo?", null);
        using var sent = await client.PostAsJsonAsync($"/v1/sessions/{id}/messages", hello, SessionJson.SnakeCase);
        string stream = await sent.Content.ReadAsStringAsync();

        Assert.Multiple(() =>
        {
            Assert.That(stream, Does.Contain($"\"type\":\"{StreamErrorKind.Budget.Wire()}\""));
            Assert.That(model.Requests, Is.Empty);
        });
    }

    /// <summary>
    /// A message that carries on past a budget, <c>carryOn</c> and no words of its own, isn't refused as
    /// empty: it streams the model's answer to our words asking it to carry on from where it stopped.
    /// </summary>
    [Test]
    public async Task ACarryOn_StreamsTheAnswer_ToOurWordsAskingToCarryOn()
    {
        var model = new FakeChatClient(_ => new ChatResponse(new ChatMessage(ChatRole.Assistant, "As I was saying")));
        await using var app = ApiTestHost.Build(model: model);
        await app.StartAsync();
        var client = app.GetTestClient();
        var open = new CreateSessionRequest(null, null, null, [TestToolset.Files.Wire()]);
        using var opened = await client.PostAsJsonAsync("/v1/sessions", open, SessionJson.SnakeCase);
        using var body = JsonDocument.Parse(await opened.Content.ReadAsStringAsync());
        string id = body.RootElement.GetProperty("session_id").GetString()!;

        // The field as the web's chat writes it, camelCase.
        using var carryOn = new StringContent("""{"carryOn":true}""", System.Text.Encoding.UTF8, "application/json");
        using var sent = await client.PostAsync($"/v1/sessions/{id}/messages", carryOn);
        string stream = await sent.Content.ReadAsStringAsync();

        Assert.Multiple(() =>
        {
            Assert.That(stream, Does.Contain("As I was saying"));
            Assert.That(model.Requests.SelectMany(asked => asked.Messages).Select(message => message.Text),
                Has.Some.Contains(MessageText.Format(ApiModelText.CarryOn)));
        });
    }
}
