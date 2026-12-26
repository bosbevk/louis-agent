using System.Text.Json;
using LouisAgent.Api.Sessions.Streaming.Claude;
using LouisAgent.Core.Agent.Approvals.Questions;
using LouisAgent.SessionStream;
using Microsoft.Extensions.AI;

namespace LouisAgent.Api.Tests.Sessions.Streaming.Claude;

/// <summary>
/// A request for approval is an event of its own in the session's stream: written with the request's id, the call's
/// id, the tool's name and its arguments, and read back as one, so a chat can show a card and answer it by its id.
/// </summary>
public class ApprovalRequestEventTests
{
    /// <summary>A request, written into the stream, reads back as an approval request carrying what it asks.</summary>
    [Test]
    public void ARequest_ReadsBackAsAnApprovalRequest_WithWhatItAsks()
    {
        var format = new ClaudeStreamFormat("session-1");
        var request = new ToolApprovalRequestContent("r1",
            new FunctionCallContent("c1", "Pay", new Dictionary<string, object?> { ["amount"] = 5 }));

        var written = format.Content(request).Single();
        var read = SessionEvent.From(written.EventType ?? "", JsonDocument.Parse(written.Data).RootElement.Clone());

        Assert.That(read, Is.TypeOf<ApprovalRequested>());
        var asked = (ApprovalRequested)read;
        Assert.Multiple(() =>
        {
            Assert.That(asked.RequestId, Is.EqualTo("r1"));
            Assert.That(asked.ToolUseId, Is.EqualTo("c1"));
            Assert.That(asked.Name, Is.EqualTo("Pay"));
            Assert.That(asked.Input.GetProperty("amount").GetInt32(), Is.EqualTo(5));
        });
    }

    /// <summary>A question the engine marked says so in its event, so a client offers no yes for the chat.</summary>
    [Test]
    public void AMarkedQuestion_SaysItIsAskedEachTime()
    {
        var request = new ToolApprovalRequestContent("r1", new FunctionCallContent("c1", "Pay"));
        // With no tool on the list, the engine marks every question.
        AskedEachTime.Mark([request], []);

        Assert.That(WrittenAndReadBack(request).EachTime, Is.True);
    }

    /// <summary>A question with no mark says it takes a yes for the chat.</summary>
    [Test]
    public void AnUnmarkedQuestion_SaysItIsNot()
    {
        var request = new ToolApprovalRequestContent("r1", new FunctionCallContent("c1", "Pay"));

        Assert.That(WrittenAndReadBack(request).EachTime, Is.False);
    }

    /// <summary>The request written into a session's stream, and read back as a chat reads it.</summary>
    private static ApprovalRequested WrittenAndReadBack(ToolApprovalRequestContent request)
    {
        var written = new ClaudeStreamFormat("session-1").Content(request).Single();
        var data = JsonDocument.Parse(written.Data).RootElement.Clone();

        return (ApprovalRequested)SessionEvent.From(written.EventType ?? "", data);
    }

    /// <summary>Text the model was writing is closed as a block before the request, so the blocks stay whole.</summary>
    [Test]
    public void OpenText_IsClosedBeforeTheRequest()
    {
        var format = new ClaudeStreamFormat("session-1");
        var request = new ToolApprovalRequestContent("r1", new FunctionCallContent("c1", "Pay"));

        _ = format.Text("I'll pay it.").ToList();
        var written = format.Content(request).Select(item => item.EventType).ToList();

        Assert.That(written, Is.EqualTo(new[] { "content_block_stop", "approval_request" }));
    }
}
