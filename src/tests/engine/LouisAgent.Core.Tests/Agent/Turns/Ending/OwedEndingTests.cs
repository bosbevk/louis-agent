using LouisAgent.Abstractions.Sessions;
using LouisAgent.Abstractions.Tools;
using LouisAgent.Core.Agent;
using LouisAgent.Core.Agent.Turns.Ending;
using LouisAgent.Core.Config.Limits;
using LouisAgent.Core.Llm.ToolChoice;
using LouisAgent.Core.Prompting.Providers;
using Microsoft.Extensions.AI;

namespace LouisAgent.Core.Tests.Agent.Turns.Ending;

/// <summary>
/// An answer that still owes its identity's ending tool on a model that can't be made to call one: it is asked again
/// with the turn's own tools and left to choose, only the owed tool runs meanwhile, and an answer that never calls it
/// fails the turn with a clear error instead of ending without it.
/// </summary>
public class OwedEndingTests
{
    /// <summary>The tool an answer must end with, and one that must not run while it is owed.</summary>
    private sealed class AskingTools
    {
        /// <summary>How often <see cref="Look"/> ran.</summary>
        internal int Looked { get; private set; }

        /// <summary>
        /// How many of the first calls to <see cref="Ask"/> are refused, as a pack refuses a bad card.
        /// </summary>
        internal int Refusals { get; init; }

        /// <summary>How often <see cref="Ask"/> was called.</summary>
        private int _asked;

        /// <summary>Asks the person, once its refusals are spent.</summary>
        [EndsTurn]
        [ToolEffect(ReadOnly = true, Idempotent = false, OpenWorld = false)]
        public string Ask() => ++_asked <= Refusals
            ? "Error: not offered. No answer. Fix the choices and call Ask again."
            : "Offered: 3 choices.";

        /// <summary>Asks for a form, which this pack always refuses.</summary>
        [EndsTurn]
        [ToolEffect(ReadOnly = true, Idempotent = true, OpenWorld = false)]
        public string Form() => "Error: not asked. No answer. Fix the form and call Form again.";

        /// <summary>Reads something more, which an ask for the ending tool must not run.</summary>
        [ToolEffect(ReadOnly = true, Idempotent = true, OpenWorld = false)]
        public string Look()
        {
            Looked++;
            return "Looked.";
        }
    }

    /// <summary>A model reply that only talks.</summary>
    private static ChatResponse Says(string text) => new(new ChatMessage(ChatRole.Assistant, text));

    /// <summary>A model reply that calls one of the tools by name, after its words when it has any.</summary>
    private static ChatResponse Calls(string tool, string? words = "Pick one.", string id = "call_1")
    {
        var call = new FunctionCallContent(id, tool, new Dictionary<string, object?>());
        IList<AIContent> contents = words is null ? [call] : [new TextContent(words), call];
        return new ChatResponse(new ChatMessage(ChatRole.Assistant, contents));
    }

    /// <summary>
    /// A turn as an identity that ends each answer with Ask, on a model that is asked for it the way
    /// <paramref name="choice"/> says.
    /// </summary>
    private static async Task RunTurnAsync(IChatClient client, IOwedToolChoice choice, AskingTools tools)
    {
        var engine = AgentEngine
            .CreateBuilder(new CompositeSkillProvider(), client, TestPaths.Agent(), new EngineLimits())
            .WithToolsets([tools]).WithThinking(ReasoningEffort.Low).WithOwedToolChoice(choice)
            .WithAudit(InMemoryAuditSink.Shared).Build();
        var guide = new TurnIdentity("guide", false, nameof(AskingTools.Ask), []);
        using var _ = TurnIdentity.Use(guide);
        await foreach (var __ in engine.StreamPromptAsync(engine.StartConversation(), "Walk me through"))
        {
        }
    }

    /// <summary>
    /// On a model left to choose, the ask sends the turn's own tools and thinking, and never requires a tool, so
    /// nothing the model checks its thinking against moves.
    /// </summary>
    [Test]
    public async Task OnAModelLeftToChoose_TheAskKeepsTheTurnsToolsAndThinking()
    {
        var client = new FakeChatClient(_ => Says("Here is the stop."), _ => Calls(nameof(AskingTools.Ask)));

        await RunTurnAsync(client, AutoToolChoice.Instance, new AskingTools());

        var (first, asked) = (client.Requests[0].Options!, client.Requests[1].Options!);
        Assert.Multiple(() =>
        {
            Assert.That(client.Requests, Has.Count.EqualTo(2));
            Assert.That(asked.ToolMode, Is.Not.EqualTo(ChatToolMode.RequireSpecific(nameof(AskingTools.Ask))));
            Assert.That(asked.Tools!.Select(tool => tool.Name), Is.EqualTo(first.Tools!.Select(tool => tool.Name)));
            Assert.That(asked.Reasoning, Is.Not.Null);
        });
    }

    /// <summary>
    /// An answer that still owes the tool is asked again, up to the turn's limit, and then the turn fails with an
    /// error naming the tool; it never ends quietly without it.
    /// </summary>
    [Test]
    public void AnAnswerThatNeverCallsTheTool_FailsTheTurn_AfterItsAsks()
    {
        var client = new FakeChatClient(_ => Says("One."), _ => Says("Two."), _ => Says("Three."),
            _ => Says("Never asked."));

        var failed = Assert.ThrowsAsync<OwedToolMissingException>(() =>
            RunTurnAsync(client, AutoToolChoice.Instance, new AskingTools()));

        Assert.Multiple(() =>
        {
            Assert.That(client.Requests, Has.Count.EqualTo(1 + new TurnLimits().EndingAsks));
            Assert.That(failed!.Tool, Is.EqualTo(nameof(AskingTools.Ask)));
            Assert.That(client.Requests[2].Messages[^1].Text, Is.Not.EqualTo(client.Requests[1].Messages[^1].Text),
                "the second ask says it is asking again");
        });
    }

    /// <summary>While the tool is owed, another tool the model calls is refused and doesn't run.</summary>
    [Test]
    public async Task WhileTheToolIsOwed_OnlyItRuns()
    {
        var tools = new AskingTools();
        var client = new FakeChatClient(_ => Says("Here is the stop."), _ => Calls(nameof(AskingTools.Look)),
            _ => Calls(nameof(AskingTools.Ask), id: "call_2"), _ => Says("Never asked."));

        await RunTurnAsync(client, AutoToolChoice.Instance, tools);

        var refused = client.Requests[2].Messages.SelectMany(message => message.Contents)
            .OfType<FunctionResultContent>().Single().Result?.ToString();
        Assert.Multiple(() =>
        {
            Assert.That(tools.Looked, Is.Zero);
            Assert.That(refused, Does.StartWith("Error:").And.Contains(nameof(AskingTools.Ask)));
            Assert.That(client.Requests, Has.Count.EqualTo(3));
        });
    }

    /// <summary>
    /// A call of the ending tool that the pack refused ended nothing: when the model then only talks, the answer still
    /// owes the tool and is asked for it again, and a turn whose every call is refused fails as one that never called.
    /// </summary>
    [Test]
    public async Task ARefusedEndingCall_StillOwesTheTool()
    {
        var tools = new AskingTools { Refusals = 1 };
        var client = new FakeChatClient(_ => Calls(nameof(AskingTools.Ask)), _ => Says("Here it is, without cards."),
            _ => Calls(nameof(AskingTools.Ask), id: "call_2"), _ => Says("Never asked."));

        await RunTurnAsync(client, AutoToolChoice.Instance, tools);

        Assert.Multiple(() =>
        {
            Assert.That(client.Requests, Has.Count.EqualTo(3), "asked again after the refused call, then answered");
            Assert.That(client.Requests[2].Messages[^1].Text, Does.Contain(nameof(AskingTools.Ask)),
                "the ask names the owed tool");
        });

        var refusing = new FakeChatClient(_ => Calls(nameof(AskingTools.Ask)), _ => Says("One."),
            _ => Calls(nameof(AskingTools.Ask), id: "call_2"), _ => Says("Two."),
            _ => Calls(nameof(AskingTools.Ask), id: "call_3"), _ => Says("Three."), _ => Says("Never asked."));
        var failed = Assert.ThrowsAsync<OwedToolMissingException>(() =>
            RunTurnAsync(refusing, AutoToolChoice.Instance, new AskingTools { Refusals = int.MaxValue }));
        Assert.That(failed!.Tool, Is.EqualTo(nameof(AskingTools.Ask)));
    }

    /// <summary>
    /// A form the pack refused closed nothing either: the answer that then only talks still owes the ending tool.
    /// </summary>
    [Test]
    public async Task ARefusedForm_LeavesTheAnswerOwingTheTool()
    {
        var client = new FakeChatClient(_ => Calls(nameof(AskingTools.Form)), _ => Says("Tell me in words, then."),
            _ => Calls(nameof(AskingTools.Ask), id: "call_2"), _ => Says("Never asked."));

        await RunTurnAsync(client, AutoToolChoice.Instance, new AskingTools());

        Assert.That(client.Requests, Has.Count.EqualTo(3), "asked for the ending tool after the refused form");
    }

    /// <summary>
    /// An answer that only thought, on a model left to choose: its call with no text before it, which carries its own
    /// words, ends the turn, with no tool ever required.
    /// </summary>
    [Test]
    public async Task AnAnswerThatOnlyThought_OnAModelLeftToChoose_IsClosedByItsCall()
    {
        var thought = new ChatResponse(new ChatMessage(ChatRole.Assistant, [new TextReasoningContent("Hm.")]));
        var client = new FakeChatClient(_ => thought, _ => Calls(nameof(AskingTools.Ask), words: null),
            _ => Says("Never asked."));

        await RunTurnAsync(client, AutoToolChoice.Instance, new AskingTools());

        Assert.Multiple(() =>
        {
            Assert.That(client.Requests, Has.Count.EqualTo(2));
            Assert.That(client.Requests.Select(request => request.Options!.ToolMode),
                Has.None.EqualTo(ChatToolMode.RequireSpecific(nameof(AskingTools.Ask))));
        });
    }
}
