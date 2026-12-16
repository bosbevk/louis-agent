using LouisAgent.Abstractions.Messages;
using LouisAgent.Core.Agent;
using LouisAgent.Core.Agent.Messages;
using LouisAgent.Core.Agent.Turns.Ending;
using Microsoft.Extensions.AI;

namespace LouisAgent.Core.Tests.Agent.Turns.Ending;

/// <summary>
/// A streamed reply joins its chat whole when the model finishes it, and cut short it leaves only its tool calls, each
/// with a result, and nothing half written.
/// </summary>
public class StreamedReplyTests
{
    /// <summary>A finished reply is added once, however often it is completed, and closing it adds nothing.</summary>
    [Test]
    public void AFinishedReply_IsAddedWholeAndOnce()
    {
        var chat = new Conversation([]);

        using (var reply = new StreamedReply(chat))
        {
            reply.Add(Update(new TextContent("Hello ")));
            reply.Add(Update(new TextContent("there.")));
            reply.Complete();
            reply.Complete();
        }

        Assert.That(chat.Messages.Select(message => message.Text), Is.EqualTo(new[] { "Hello there." }));
    }

    /// <summary>A reply cut short before any call leaves the chat as it was.</summary>
    [Test]
    public void AReplyCutShortBeforeAnyCall_LeavesNothing()
    {
        var chat = new Conversation([]);

        using (var reply = new StreamedReply(chat))
            reply.Add(Update(new TextContent("Half an ans")));

        Assert.That(chat.Messages, Is.Empty);
    }

    /// <summary>
    /// What the model was still writing after its last call goes, though it is part of the same message, and the whole
    /// thought before the call stays with its signature.
    /// </summary>
    [Test]
    public void WhatFollowsTheLastCall_IsNotKept()
    {
        var chat = new Conversation([]);

        using (var reply = new StreamedReply(chat))
        {
            reply.Add(Update(new TextReasoningContent("A whole thought.")));
            reply.Add(Update(new TextReasoningContent(null) { ProtectedData = "signed" }));
            reply.Add(Update(new FunctionCallContent("c1", "Pay")));
            reply.Add(Update(new TextReasoningContent("Half a tho")));
        }

        var thoughts = chat.Messages.SelectMany(message => message.Contents).OfType<TextReasoningContent>().ToList();
        Assert.Multiple(() =>
        {
            Assert.That(thoughts.Select(thought => (thought.Text, thought.ProtectedData)),
                Is.EqualTo(new[] { ("A whole thought.", "signed") }));
            Assert.That(ClosedCalls(chat), Is.EqualTo(new[] { "c1" }));
        });
    }

    /// <summary>A request for approval in the same message as a call goes, and the call stays and is closed.</summary>
    [Test]
    public void ARequestForApprovalBesideACall_IsNotKept()
    {
        var chat = new Conversation([]);

        using (var reply = new StreamedReply(chat))
        {
            reply.Add(Update(new ToolApprovalRequestContent("r1", new FunctionCallContent("c1", "Pay"))));
            reply.Add(Update(new FunctionCallContent("c2", "Look")));
        }

        Assert.Multiple(() =>
        {
            Assert.That(chat.Messages.SelectMany(message => message.Contents).OfType<ToolApprovalRequestContent>(),
                Is.Empty);
            Assert.That(ClosedCalls(chat), Is.EqualTo(new[] { "c2" }));
        });
    }

    /// <summary>The calls the chat's last message closes as ones that may have run.</summary>
    private static IEnumerable<string> ClosedCalls(Conversation chat) => chat.Messages.LastOrDefault()?.Contents
        .OfType<FunctionResultContent>()
        .Where(result => result.Result as string == MessageText.Format(AgentToolMessage.CallInterrupted))
        .Select(result => result.CallId) ?? [];

    /// <summary>One update of the model's message.</summary>
    private static ChatResponseUpdate Update(AIContent content) =>
        new(ChatRole.Assistant, [content]) { MessageId = "answer" };
}
