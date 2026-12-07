using LouisAgent.Core.Agent;
using LouisAgent.Core.Config.Limits;
using LouisAgent.Core.Agent.Tools;
using LouisAgent.Core.Llm.Thinking;
using LouisAgent.Core.Prompting.Providers;
using Microsoft.Extensions.AI;

namespace LouisAgent.Core.Tests.Agent;

/// <summary>
/// A saved chat brought back: on the tools it was saved with its turns come back whole, thinking included; on tools a
/// release moved since, the default strategy strips the thinking, which would no longer match, and keeps the rest.
/// </summary>
public class ResumeConversationTests
{
    /// <summary>An engine on the sample skills, offering its own tools.</summary>
    private static AgentEngine Engine() =>
        AgentEngine.CreateBuilder(new MarkdownSkillProvider(TestPaths.SampleSkills), new FakeChatClient(),
            TestPaths.Agent(), new EngineLimits()).WithAudit(InMemoryAuditSink.Shared).Build();

    /// <summary>
    /// A saved turn: the question, the model's thinking, its words and a call, the result, the answer.
    /// </summary>
    private static ChatMessage[] SavedTurn() =>
    [
        new(ChatRole.User, "What time is it?"),
        new(ChatRole.Assistant,
        [
            new TextReasoningContent("The clock tool knows."), new TextContent("Let me look."),
            new FunctionCallContent("c1", "GetToday")
        ]),
        new(ChatRole.Tool, [new FunctionResultContent("c1", "Tuesday")]),
        new(ChatRole.Assistant, "It's Tuesday.")
    ];

    /// <summary>Every piece of the chat's messages after its opening, in order.</summary>
    private static List<AIContent> Restored(Conversation conversation) =>
        [.. conversation.Messages.Skip(1).SelectMany(message => message.Contents)];

    /// <summary>On tools moved since, the thinking goes and the words, the call and its result stay.</summary>
    [Test]
    public void OnToolsMovedSince_TheThinkingIsStripped_TheRestKept()
    {
        var conversation = Engine().ResumeConversation("You tell the time.", [new ToolsFingerprint("older tools")],
            SavedTurn());

        var restored = Restored(conversation);

        Assert.Multiple(() =>
        {
            Assert.That(restored.OfType<TextReasoningContent>(), Is.Empty, "the thinking");
            Assert.That(restored.OfType<TextContent>().Select(text => text.Text),
                Is.EqualTo(new[] { "What time is it?", "Let me look.", "It's Tuesday." }), "the words");
            Assert.That(restored.OfType<FunctionCallContent>().Single().Name, Is.EqualTo("GetToday"), "the call");
            Assert.That(restored.OfType<FunctionResultContent>().Single().Result, Is.EqualTo("Tuesday"), "its result");
        });
    }

    /// <summary>A strategy that keeps the turns and marks every request it prepares.</summary>
    private sealed class Marking : IStaleThinking
    {
        /// <summary>The saved turns, as they were.</summary>
        public IReadOnlyList<ChatMessage> Restore(IReadOnlyList<ChatMessage> saved) => saved;

        /// <summary>The request, marked as prepared.</summary>
        public ChatOptions Prepare(ChatOptions options)
        {
            var prepared = options.Clone();
            (prepared.AdditionalProperties ??= [])["prepared"] = true;
            return prepared;
        }
    }

    /// <summary>
    /// Each request of a chat resumed on moved tools goes through the provider's strategy; one on the same tools
    /// doesn't.
    /// </summary>
    [TestCase(true)]
    [TestCase(false)]
    public async Task ARequestOfAChatResumedOnMovedTools_IsPreparedByTheStrategy(bool moved)
    {
        var client = new FakeChatClient(_ => new ChatResponse(new ChatMessage(ChatRole.Assistant, "Wednesday.")));
        var engine = AgentEngine.CreateBuilder(new MarkdownSkillProvider(TestPaths.SampleSkills), client,
                TestPaths.Agent(), new EngineLimits()).WithStaleThinking(new Marking())
            .WithAudit(InMemoryAuditSink.Shared)
            .Build();
        var saved = moved ? new ToolsFingerprint("older tools") : ToolsFingerprint.Of(engine.Tools);
        var conversation = engine.ResumeConversation("You tell the time.", [saved], SavedTurn());

        await engine.ProcessPromptAsync(conversation, "And tomorrow?");

        Assert.That(client.Requests[0].Options!.AdditionalProperties?.ContainsKey("prepared") == true,
            Is.EqualTo(moved));
    }

    /// <summary>On the tools it was saved with, the chat comes back whole, thinking and all.</summary>
    [Test]
    public void OnTheSameTools_TheTurnsComeBackWhole()
    {
        var engine = Engine();
        var today = ToolsFingerprint.Of(engine.Tools);

        var conversation = engine.ResumeConversation("You tell the time.", [today], SavedTurn());

        Assert.That(Restored(conversation).OfType<TextReasoningContent>().Single().Text,
            Is.EqualTo("The clock tool knows."));
    }

    /// <summary>
    /// A chat with turns sent today's tools and turns sent older ones is on moved tools, whatever order they came in:
    /// the older turns' thinking would no longer match.
    /// </summary>
    [Test]
    public void WithAnyTurnOnOtherTools_TheThinkingIsStripped()
    {
        var engine = Engine();
        var today = ToolsFingerprint.Of(engine.Tools);

        var conversation = engine.ResumeConversation("You tell the time.",
            [new ToolsFingerprint("older tools"), today], SavedTurn());

        Assert.Multiple(() =>
        {
            Assert.That(conversation.ToolsChangedSinceSaved, Is.True);
            Assert.That(Restored(conversation).OfType<TextReasoningContent>(), Is.Empty);
        });
    }
}
