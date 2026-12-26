using System.Text.Json;
using LouisAgent.Abstractions.Sessions;
using LouisAgent.Core.Agent;
using LouisAgent.Core.Agent.Approvals;
using LouisAgent.Core.Agent.Approvals.Answers;
using LouisAgent.Core.Agent.Tools;
using LouisAgent.Core.Config.Limits;
using LouisAgent.Core.Prompting.Providers;
using LouisAgent.SessionStream.Wire.Requests.Approvals;
using LouisAgent.Testing;
using Microsoft.Extensions.AI;

namespace LouisAgent.Core.Tests.Agent.Approvals.Questions;

/// <summary>
/// The mark on a question asked about every time is for the people who are asked and the engine, never for the model.
/// </summary>
public class MarkIsNotSentTests
{
    /// <summary>The mark's name, as the chat's history keeps it.</summary>
    private const string Mark = "asked_each_time";

    /// <summary>
    /// A marked question is answered once and the turn goes on, and no request the model was sent carries the mark, on
    /// a content or on the call inside one.
    /// </summary>
    [Test]
    public async Task NoRequestToTheModel_CarriesTheMark()
    {
        var (engine, model, chat) = await AskedChatAsync();

        string question = chat.Messages.SelectMany(message => message.Contents)
            .OfType<ToolApprovalRequestContent>().Single().RequestId;
        engine.AnswerApproval(chat, question, ApprovalChoice.Approved);
        await ReadAsync(engine.StreamAnswersAsync(chat));

        Assert.Multiple(() =>
        {
            Assert.That(Written(chat.Messages), Does.Contain(Mark), "the question was never marked");
            Assert.That(model.Requests, Has.Count.EqualTo(2), "the turn didn't go on");
            Assert.That(model.Requests.Select(request => Written(request.Messages)), Has.None.Contains(Mark),
                "the model was sent the mark");
        });
    }

    /// <summary>What the engine hands the tool loop has left the mark behind already.</summary>
    [Test]
    public async Task TheToolLoopsOwnCopy_CarriesNoMark()
    {
        var (_, _, chat) = await AskedChatAsync();

        var handed = ToolLoopHistory.From(chat.Messages);

        Assert.Multiple(() =>
        {
            Assert.That(Written(chat.Messages), Does.Contain(Mark), "the question was never marked");
            Assert.That(Written(handed), Does.Not.Contain(Mark), "the tool loop was handed the mark");
        });
    }

    /// <summary>A chat whose model asked to pay, with its question, which is asked every time, waiting.</summary>
    private static async Task<(AgentEngine Engine, FakeChatClient Model, Conversation Chat)> AskedChatAsync()
    {
        var arguments = new Dictionary<string, object?> { ["amount"] = 5 };
        var pay = new FunctionCallContent("c1", nameof(PayTools.Pay), arguments);
        var model = new FakeChatClient(_ => new ChatResponse(new ChatMessage(ChatRole.Assistant, [pay])),
            _ => new ChatResponse(new ChatMessage(ChatRole.Assistant, "done")));
        var engine = AgentEngine
            .CreateBuilder(new CompositeSkillProvider(), model, TestPaths.Agent(), new EngineLimits())
            .WithToolsets([new PayTools()]).WithApprovals(new AsksEachTime()).WithAudit(InMemoryAuditSink.Shared)
            .Build();
        var chat = engine.StartConversation();
        await ReadAsync(engine.StreamPromptAsync(chat, "pay 5"));
        return (engine, model, chat);
    }

    /// <summary>The messages as JSON, with every property of each content and of the call inside it.</summary>
    private static string Written(IEnumerable<ChatMessage> messages) =>
        JsonSerializer.Serialize(messages, AIJsonUtilities.DefaultOptions);

    /// <summary>Reads a turn to its end, since it runs only while it is read.</summary>
    private static async Task ReadAsync(IAsyncEnumerable<ChatResponseUpdate> turn)
    {
        await foreach (var _ in turn)
        {
            // Each update is let go; the chat and the model keep what the tests read.
        }
    }

    /// <summary>A host's own policy that asks every time, whatever the tool.</summary>
    private sealed class AsksEachTime : IApprovalPolicy
    {
        /// <inheritdoc />
        public ToolApproval Decide(ToolEffect effect, string tool, TurnIdentity? identity) => ToolApproval.AskEachTime;
    }
}
