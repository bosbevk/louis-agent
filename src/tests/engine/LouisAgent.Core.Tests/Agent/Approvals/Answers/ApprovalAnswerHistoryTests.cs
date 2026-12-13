using System.Text.Json;
using LouisAgent.Abstractions.Messages;
using LouisAgent.SessionStream.Wire.Replies.Approvals;
using LouisAgent.SessionStream.Wire.Requests.Approvals;
using LouisAgent.Core.Agent.Messages;
using Microsoft.Extensions.AI;

namespace LouisAgent.Core.Tests.Agent.Approvals.Answers;

/// <summary>
/// What an answer does to the chat's history: nothing, while it waits and when the turn goes on; a chat stored and read
/// back is answered from its restored request; a history that can't say which call a request is for is refused; and
/// the model is told plainly that the person said no.
/// </summary>
public class ApprovalAnswerHistoryTests
{
    /// <summary>
    /// Recording the answers and the turn they send leave every earlier message as it was: the same objects, written
    /// the same, and each call's own state unchanged.
    /// </summary>
    [Test]
    public async Task AnsweringAndGoingOn_LeaveEveryEarlierMessageAsItWas()
    {
        var chat = new PayingChat(5, 9);
        await chat.AskAsync();
        var before = chat.Conversation.Messages.ToList();
        string written = Written(before);
        var calls = CallStates(before);

        chat.Answer("c1", approved: true);
        chat.Answer("c2", approved: false);
        int whileWaiting = chat.Conversation.Messages.Count;
        await chat.ResumeAsync();
        var earlier = chat.Conversation.Messages.Take(before.Count).ToList();

        Assert.Multiple(() =>
        {
            Assert.That(whileWaiting, Is.EqualTo(before.Count), "recording an answer added to the history");
            Assert.That(earlier, Is.EqualTo(before).Using<ChatMessage>(ReferenceEquals));
            Assert.That(Written(earlier), Is.EqualTo(written));
            Assert.That(CallStates(earlier), Is.EqualTo(calls), "the turn changed a call in the history");
        });
    }

    /// <summary>
    /// A waiting chat, written and read back as a stored chat is, is answered from its restored request, and the call
    /// runs once.
    /// </summary>
    [Test]
    public async Task AWaitingChat_StoredAndReadBack_IsAnsweredFromTheRestoredRequest()
    {
        var chat = new PayingChat(5);
        await chat.AskAsync();
        var saved = chat.Conversation.Messages.Skip(1).ToList();
        var restored = JsonSerializer.Deserialize<List<ChatMessage>>(Written(saved), AIJsonUtilities.DefaultOptions);

        chat.Conversation = chat.Engine.ResumeConversation(chat.Conversation.Messages[0].Text,
            [chat.Conversation.ToolsFingerprint!], restored ?? []);
        var receipt = chat.Answer("c1", approved: true);
        await chat.ResumeAsync();

        Assert.Multiple(() =>
        {
            Assert.That(receipt.Status, Is.EqualTo(ApprovalAnswerStatus.Recorded));
            Assert.That(chat.Paid, Is.EqualTo(new[] { 5 }));
        });
    }

    /// <summary>
    /// After the turn the answers sent, the person's next message goes through, in the same chat and in one stored and
    /// read back, and the settled call doesn't run again.
    /// </summary>
    [TestCase(false)]
    [TestCase(true)]
    public async Task AfterTheAnsweredTurn_TheNextMessageGoesThrough(bool storedAndReadBack)
    {
        var chat = new PayingChat(5);
        await chat.AskAsync();
        chat.Answer("c1", approved: true);
        await chat.ResumeAsync();
        if (storedAndReadBack)
        {
            var restored = JsonSerializer.Deserialize<List<ChatMessage>>(
                Written(chat.Conversation.Messages.Skip(1)), AIJsonUtilities.DefaultOptions);
            chat.Conversation = chat.Engine.ResumeConversation(chat.Conversation.Messages[0].Text,
                [chat.Conversation.ToolsFingerprint!], restored ?? []);
        }

        var next = await chat.SayAsync("thanks");

        Assert.Multiple(() =>
        {
            Assert.That(next.SelectMany(update => update.Contents).OfType<TextContent>().Select(text => text.Text),
                Does.Contain("done"));
            Assert.That(chat.Paid, Is.EqualTo(new[] { 5 }));
        });
    }

    /// <summary>A history with one request id on two calls can't say which call is meant, and is refused.</summary>
    [Test]
    public void AHistoryWithARequestIdTwice_IsRefused()
    {
        var chat = new PayingChat();
        List<ChatMessage> saved =
        [
            new(ChatRole.User, "pay"),
            new(ChatRole.Assistant, [Request("r1", "c1", 5), Request("r1", "c2", 9)])
        ];
        chat.Conversation = chat.Engine.ResumeConversation("prompt", null, saved);

        var receipt = chat.Engine.AnswerApproval(chat.Conversation, "r1", ApprovalChoice.Approved);

        Assert.That(receipt.Status, Is.EqualTo(ApprovalAnswerStatus.UnreadableHistory));
    }

    /// <summary>A history with one call asked about by two requests can't say which answer is its, and is refused.</summary>
    [Test]
    public void AHistoryWithACallIdOnTwoRequests_IsRefused()
    {
        var chat = new PayingChat();
        List<ChatMessage> saved =
        [
            new(ChatRole.User, "pay"),
            new(ChatRole.Assistant, [Request("r1", "c1", 5), Request("r2", "c1", 9)])
        ];
        chat.Conversation = chat.Engine.ResumeConversation("prompt", null, saved);

        var receipt = chat.Engine.AnswerApproval(chat.Conversation, "r1", ApprovalChoice.Approved);

        Assert.That(receipt.Status, Is.EqualTo(ApprovalAnswerStatus.UnreadableHistory));
    }

    /// <summary>
    /// A history holding a request about something other than a function's call can't say what the answer would run,
    /// and is refused, a function's request beside it too.
    /// </summary>
    [Test]
    public void AHistoryWithARequestNotAboutAFunctionCall_IsRefused()
    {
        var chat = new PayingChat();
        var hosted = new ToolApprovalRequestContent("r2", new McpServerToolCallContent("c2", "search", "server"));
        List<ChatMessage> saved =
        [
            new(ChatRole.User, "pay"),
            new(ChatRole.Assistant, [Request("r1", "c1", 5), hosted])
        ];
        chat.Conversation = chat.Engine.ResumeConversation("prompt", null, saved);

        var receipt = chat.Engine.AnswerApproval(chat.Conversation, "r1", ApprovalChoice.Approved);

        Assert.That(receipt.Status, Is.EqualTo(ApprovalAnswerStatus.UnreadableHistory));
    }

    /// <summary>The model reads, for the rejected call, that the person said no.</summary>
    [Test]
    public async Task ARejectedCall_TellsTheModelThePersonSaidNo()
    {
        var chat = new PayingChat(5);
        await chat.AskAsync();
        chat.Answer("c1", approved: false);

        await chat.ResumeAsync();

        var result = chat.Model.Requests[^1].Messages.SelectMany(message => message.Contents)
            .OfType<FunctionResultContent>().Single(content => content.CallId == "c1");
        Assert.Multiple(() =>
        {
            Assert.That(result.Result?.ToString(),
                Does.Contain(MessageText.Format(AgentToolMessage.ApprovalRejected)));
            Assert.That(chat.Paid, Is.Empty);
        });
    }

    /// <summary>A request in a stored history, for a call to pay this amount.</summary>
    private static ToolApprovalRequestContent Request(string requestId, string callId, int amount) =>
        new(requestId, new FunctionCallContent(callId, nameof(PayTools.Pay),
            new Dictionary<string, object?> { ["amount"] = amount }));

    /// <summary>The messages as a stored chat writes them.</summary>
    private static string Written(IEnumerable<ChatMessage> messages) =>
        JsonSerializer.Serialize(messages, AIJsonUtilities.DefaultOptions);

    /// <summary>Each call in the messages, with whether it is marked as only a record.</summary>
    private static List<(FunctionCallContent Call, bool InformationalOnly)> CallStates(
        IEnumerable<ChatMessage> messages) =>
    [
        .. messages.SelectMany(message => message.Contents)
            .SelectMany(content => content switch
            {
                FunctionCallContent call => [call],
                ToolApprovalRequestContent { ToolCall: FunctionCallContent call } => [call],
                _ => Array.Empty<FunctionCallContent>()
            })
            .Select(call => (call, call.InformationalOnly))
    ];
}
