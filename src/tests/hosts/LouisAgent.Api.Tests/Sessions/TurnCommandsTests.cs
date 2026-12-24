using System.Text.Json.Nodes;
using System.Xml.Linq;
using LouisAgent.Abstractions.Packs.Toolsets;
using LouisAgent.Abstractions.Sessions;
using LouisAgent.Api.Config.Limits;
using LouisAgent.Api.Endpoints.Routing;
using LouisAgent.Core.Config.Limits;
using LouisAgent.Core.Sessions.SubSessions;
using LouisAgent.Api.Sessions;
using LouisAgent.Core.Agent;
using LouisAgent.Core.Agent.Approvals;
using LouisAgent.Core.Agent.Tools;
using LouisAgent.Core.Prompting.Providers;
using LouisAgent.Core.Usage.Records;
using LouisAgent.SessionStream.Wire.Requests;
using LouisAgent.Web.Text;
using Microsoft.Extensions.AI;

namespace LouisAgent.Api.Tests.Sessions;

/// <summary>
/// The engine's typed commands, <c>/help</c> and <c>/approve</c> among them, are the operator's own: a site visitor's
/// chat, which the open door admitted and tagged, and a chat an agent asked for send them to the model as words.
/// </summary>
public class TurnCommandsTests
{
    /// <summary>A visitor's chat: opened through the open door, tagged for the ledger as the door's.</summary>
    private static readonly UsageTags Visitors = new(null, null, OpenDoor.LedgerService);

    /// <summary>
    /// What came back, and whether the model was asked at all, for one message in a session so tagged and this deep.
    /// </summary>
    /// <param name="message">What was typed.</param>
    /// <param name="tags">Whose chat it is.</param>
    /// <param name="policy">The host's rule for its tools; none runs every one.</param>
    /// <param name="who">The identity the chat runs as, if any.</param>
    /// <param name="depth">How deep the chat sits: 0 for the operator's own, more for one an agent asked for.</param>
    private static async Task<(bool Asked, string Streamed)> SendAsync(string message, UsageTags tags,
        IApprovalPolicy? policy = null, TurnIdentity? who = null, int depth = 0)
    {
        bool asked = false;
        var model = new FakeChatClient(_ =>
        {
            asked = true;
            return new ChatResponse(new ChatMessage(ChatRole.Assistant, "The model's answer."));
        });
        var engine = AgentEngine
            .CreateBuilder(new CompositeSkillProvider(), model, TestPaths.Agent(), new EngineLimits())
            .WithToolsets([]).WithUsage(new ListUsageSink()).WithAudit(InMemoryAuditSink.Shared)
            .WithApprovals(policy).Build();
        var streamed = await StreamAsync(engine, message, tags, who, depth);
        return (asked, string.Concat(streamed));
    }

    /// <summary>Every event's data for one message in a new session of this engine, this deep.</summary>
    private static async Task<IReadOnlyList<string>> StreamAsync(AgentEngine engine, string message, UsageTags tags,
        TurnIdentity? who = null, int depth = 0)
    {
        var session = new AgentSession("sess_commands", engine, [], depth, tags,
            new SubSessionRegistry(new DelegationLimits()), new ApiLimits(), who: who);
        Assert.That(session.TryStartTurn(CancellationToken.None, out var turn), Is.True);

        var streamed = new List<string>();
        await foreach (var item in TurnStream.StreamTurnAsync(engine, session, message, turn)) streamed.Add(item.Data);
        return streamed;
    }

    /// <summary>A visitor's command is a message like any other: the model answers it, not the engine.</summary>
    [TestCase("/approve", "Usage: /approve")]
    [TestCase("/help", "/help: lists what you can type")]
    [TestCase("/tools", "GetToday")]
    [TestCase("/usgae", "did you mean /usage?")]
    public async Task AVisitorsCommand_GoesToTheModel(string command, string enginesAnswer)
    {
        var (asked, streamed) = await SendAsync(command, Visitors);

        Assert.Multiple(() =>
        {
            Assert.That(asked, Is.True);
            Assert.That(streamed, Does.Contain("The model's answer."));
            Assert.That(streamed, Does.Not.Contain(enginesAnswer));
        });
    }

    /// <summary>
    /// A command's words in a chat an agent asked for, told by its depth or by the turn it was asked from, are a
    /// message like any other: the model answers them, not the engine.
    /// </summary>
    [TestCase(1, "sess_asker#1", "/help", "/help: lists what you can type")]
    [TestCase(2, null, "/help", "/help: lists what you can type")]
    [TestCase(0, "sess_asker#1", "/help", "/help: lists what you can type")]
    [TestCase(1, "sess_asker#1", "/tools", "GetToday")]
    [TestCase(1, "sess_asker#1", "/reject x", "is waiting; /skills lists the drafts.")]
    public async Task ACommandInAnAskedChat_GoesToTheModel(int depth, string? parent, string command,
        string enginesAnswer)
    {
        var tags = new UsageTags(null, null, null, parent);

        var (asked, streamed) = await SendAsync(command, tags, depth: depth);

        Assert.Multiple(() =>
        {
            Assert.That(asked, Is.True);
            Assert.That(streamed, Does.Contain("The model's answer."));
            Assert.That(streamed, Does.Not.Contain(enginesAnswer));
        });
    }

    /// <summary>The operator's command is answered by the engine at once, and the model isn't asked.</summary>
    [TestCase("/approve", "Usage: /approve")]
    [TestCase("/help", "/help: lists what you can type")]
    [TestCase("/tools", @"Doesn't need your yes:\n- `GetToday`: `")]
    [TestCase("/usgae", "did you mean /usage?")]
    public async Task TheOperatorsCommand_IsAnsweredByTheEngine(string command, string enginesAnswer)
    {
        var (asked, streamed) = await SendAsync(command, UsageTags.None);

        Assert.Multiple(() =>
        {
            Assert.That(asked, Is.False);
            Assert.That(streamed, Does.Contain(enginesAnswer));
        });
    }

    /// <summary>
    /// The operator reads which tools wait as the host's rule has it for the identity this chat runs as, which is whom
    /// it is asked for before a call.
    /// </summary>
    [TestCase("shop", @"Needs your yes before it runs:\n- `GetToday`: `")]
    [TestCase("guide", @"Doesn't need your yes:\n- `GetToday`: `")]
    public async Task TheListOfTools_AsksTheRuleForTheChatsIdentity(string identity, string list)
    {
        var who = new TurnIdentity(identity, IsDemonstration: false);

        var (_, streamed) = await SendAsync("/tools", UsageTags.None, new AsksInTheShop(), who);

        Assert.That(streamed, Does.Contain(list));
    }

    /// <summary>
    /// The web draws the list as the engine meant it: each tool in an item of its own, the headings and the notes in
    /// none, and a tool's own words as they are, with no link and nothing bold.
    /// </summary>
    [Test]
    public async Task TheListOfTools_IsDrawnByTheWeb_WithNothingOfAToolsOwn()
    {
        const string evil = "Looks \"here\" **now** [x](https://evil.example) ` end";
        var silent = new ToolsetReason("The server gate hasn't answered since noon", IsOff: false);
        var engine = AgentEngine
            .CreateBuilder(new CompositeSkillProvider(), new FakeChatClient(), TestPaths.Agent(), new EngineLimits())
            .WithToolsets([Tool("Pay", "Pays an amount."), Tool("Look", "Looks around."), Tool("gate_look", evil)])
            .WithUsage(new ListUsageSink()).WithAudit(InMemoryAuditSink.Shared).WithApprovals(new AsksToPay())
            .WithToolsetNotes(() => [silent]).Build();

        var events = await StreamAsync(engine, "/tools", UsageTags.None);
        string html = Markdown.ToHtml(string.Concat(events.Select(ReadText))).Value;

        var page = XElement.Parse($"<div>{html}</div>");
        string[] items = [.. page.Descendants("li").Select(item => item.Value.Trim())];
        Assert.Multiple(() =>
        {
            Assert.That(items.Select(item => item.Split(':')[0]),
                Is.EqualTo(new[] { "Pay", "GetToday", "Look", "gate_look" }), "one tool in each item");
            Assert.That(items[0], Is.EqualTo("Pay: Pays an amount."));
            Assert.That(items[^1], Is.EqualTo(
                @"gate_look: Looks ""here"" **now** [x](https://evil.example) \u0060 end"));
            Assert.That(page.Elements("p").Select(said => said.Value), Is.EqualTo(new[]
            {
                "Needs your yes before it runs:", "Doesn't need your yes:",
                "Note: The server gate hasn't answered since noon."
            }), "the headings and the note, in no item");
            Assert.That(page.Descendants("a").Concat(page.Descendants("strong")), Is.Empty);
        });
    }

    /// <summary>A tool that does nothing, by this name and with these words of its own.</summary>
    private static AIFunction Tool(string name, string description) =>
        AIFunctionFactory.Create(() => "", name, description);

    /// <summary>The words an event adds to the answer, as a browser reads them; none when it adds none.</summary>
    private static string? ReadText(string data) => (string?)JsonNode.Parse(data)?["delta"]?["text"];

    /// <summary>A rule that asks before it pays, and before nothing else.</summary>
    private sealed class AsksToPay : IApprovalPolicy
    {
        /// <inheritdoc/>
        public ToolApproval Decide(ToolEffect effect, string tool, TurnIdentity? identity) =>
            tool == "Pay" ? ToolApproval.Ask : ToolApproval.Run;
    }

    /// <summary>A rule that asks only in the shop's own chats.</summary>
    private sealed class AsksInTheShop : IApprovalPolicy
    {
        /// <inheritdoc/>
        public ToolApproval Decide(ToolEffect effect, string tool, TurnIdentity? identity) =>
            identity?.Name == "shop" ? ToolApproval.Ask : ToolApproval.Run;
    }

    /// <summary>A command's word sent with a file is a message about that file, typed right or wrong.</summary>
    [TestCase("/usage")]
    [TestCase("/usgae")]
    public async Task ACommandSentWithAFile_GoesToTheModel(string command)
    {
        var note = new AttachmentRequest("notes.md", "Melktert on Sunday.");
        var message = new SendMessageRequest(command, [note]);

        var (asked, streamed) = await SendAsync(TurnStream.BuildPrompt(message, new ApiLimits()), UsageTags.None);

        Assert.Multiple(() =>
        {
            Assert.That(asked, Is.True);
            Assert.That(streamed, Does.Contain("The model's answer."));
        });
    }
}
