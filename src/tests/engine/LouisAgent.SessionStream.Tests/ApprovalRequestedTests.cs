using System.Text.Json;

namespace LouisAgent.SessionStream.Tests;

/// <summary>
/// A request for approval in the stream is read as its own event, with the request's id, the call's id, the tool's
/// name and its arguments; one with a part missing still reads, its missing part none.
/// </summary>
public class ApprovalRequestedTests
{
    /// <summary>An approval request, as the API streams it, reads as one with every part.</summary>
    [Test]
    public void AnApprovalRequest_ReadsAsItsEvent_WithEveryPart()
    {
        var data = JsonDocument.Parse(
            """
            {"type":"approval_request","request_id":"r1","tool_use_id":"c1","name":"Pay","input":{"amount":5}}
            """).RootElement;

        var read = SessionEvent.From("approval_request", data.Clone());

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

    /// <summary>A request with no id reads with none, so a chat can't answer what it can't name.</summary>
    [Test]
    public void ARequestWithNoId_ReadsWithNone()
    {
        var data = JsonDocument.Parse("""{"type":"approval_request","name":"Pay"}""").RootElement;

        var read = (ApprovalRequested)SessionEvent.From("approval_request", data.Clone());

        Assert.Multiple(() =>
        {
            Assert.That(read.RequestId, Is.Null);
            Assert.That(read.Input.ValueKind, Is.EqualTo(JsonValueKind.Undefined));
        });
    }
}
