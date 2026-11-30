using System.Text.Json;
using LouisAgent.Testing;
using Microsoft.Extensions.AI;
using static LouisAgent.Core.Tests.Agent.Approvals.Proof.ApprovalScript;

namespace LouisAgent.Core.Tests.Agent.Approvals.Proof;

/// <summary>
/// The sixth promise: the history survives the pause. A chat that waits for an answer is stored, as the API stores a
/// turn, and read back, and the answer to the restored request still resumes the call.
/// </summary>
public class ApprovalPauseTests
{
    /// <summary>
    /// The waiting chat, written and read back as a stored turn is, is answered from the restored request, and the call
    /// runs once.
    /// </summary>
    [Test]
    public async Task AWaitingChat_StoredAndReadBack_IsAnsweredFromTheRestoredRequest()
    {
        var script = new ApprovalScript();
        var model = new FakeChatClient(_ => Calls(PayCall("c1", 5)), _ => Says("paid"));
        var client = PipelineOver(model, concurrent: false);
        List<ChatMessage> history = [new(ChatRole.User, "pay 5")];

        var asked = await TurnAsync(client, history, [script.Guarded]);
        history.AddRange(asked.Messages);
        var restored = RoundTrip(history);
        var request = RequestsIn(new ChatResponse(restored)).Single();
        restored.Add(new ChatMessage(ChatRole.User, [request.CreateResponse(approved: true)]));
        await TurnAsync(client, restored, [script.Guarded]);

        Assert.Multiple(() =>
        {
            Assert.That(request.ToolCall.CallId, Is.EqualTo("c1"));
            Assert.That(script.Paid, Is.EqualTo(new[] { 5 }));
        });
    }

    /// <summary>The history as the API's store writes it.</summary>
    private static string Written(List<ChatMessage> history) =>
        JsonSerializer.Serialize(history, AIJsonUtilities.DefaultOptions);

    /// <summary>The history written and read back as the API's store does.</summary>
    private static List<ChatMessage> RoundTrip(List<ChatMessage> history) =>
        JsonSerializer.Deserialize<List<ChatMessage>>(Written(history), AIJsonUtilities.DefaultOptions) ?? [];
}
