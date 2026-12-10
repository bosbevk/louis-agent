using LouisAgent.Core.Delegation.Addresses;
using LouisAgent.Evals.Files;
using LouisAgent.Evals.Files.Windows;
using LouisAgent.Evals.Grading;
using LouisAgent.Evals.Runs;
using LouisAgent.Evals.Runs.Stops;
using LouisAgent.Testing;
using Microsoft.Extensions.AI;
using static LouisAgent.Evals.Tests.Runs.FakeSessionsApi;

namespace LouisAgent.Evals.Tests.Runs.Windows;

/// <summary>
/// A person may carry on in an asked agent's own window between two turns, as a visitor does on a demo page: the
/// conversation says what they wrote there, and it goes to that agent's session before the next turn is asked.
/// </summary>
public class AskedWindowsTests
{
    private static readonly AgentAddress Guide = new("louis-agent-guide", "window");
    private static readonly AgentAddress Guesthouse = new("seemeeu-guesthouse", null);
    private static readonly RunTrial Trial = new("20261209-180000-guide", "guide-window-moved", 1);

    /// <summary>The guide asks the guesthouse, the visitor writes in its window, then asks the guide again.</summary>
    private static readonly Conversation WroteInItsWindow = new("guide-window-moved",
    [
        new Turn("Ask the guesthouse whether it has a sea view."),
        new Turn("What happened there?")
        {
            Window = new WindowMessage(Guesthouse, "Is there parking?")
        }
    ]);

    /// <summary>
    /// What the person wrote in the window goes to the session the guesthouse answered on, between the two turns.
    /// </summary>
    [Test]
    public async Task WhatTheyWroteInTheWindow_GoesToTheAskedAgentsSession_BeforeTheNextTurn()
    {
        var api = new FakeSessionsApi(AskedAgent("seemeeu-guesthouse", "sess_child", "Yes, two rooms."),
            Answered("Free parking."), Answered("They asked about parking."));

        await Player(api).PlayAsync(Guide, WroteInItsWindow, Trial);

        Assert.Multiple(() =>
        {
            Assert.That(api.Calls(),
                Is.EqualTo(new[]
                {
                    "POST /v1/sessions", "POST /v1/sessions/s-1/messages",
                    "POST /v1/sessions/sess_child/messages", "POST /v1/sessions/s-1/messages",
                    "DELETE /v1/sessions/s-1"
                }));
            Assert.That(api.Asked()[1], Is.EqualTo("Is there parking?"));
        });
    }

    /// <summary>A window no turn has asked yet is the file's mistake, so the play stops and says which agent.</summary>
    [Test]
    public void AWindowNoTurnAsked_StopsThePlay_NamingTheAgent()
    {
        var api = new FakeSessionsApi(Answered("I didn't ask it."), Answered("No."));

        var stopped = Assert.ThrowsAsync<WindowNotAskedException>(() =>
            Player(api).PlayAsync(Guide, WroteInItsWindow, Trial));

        Assert.Multiple(() =>
        {
            Assert.That(stopped!.Message, Does.Contain("seemeeu-guesthouse"));
            Assert.That(api.Calls()[^1], Is.EqualTo("DELETE /v1/sessions/s-1"));
        });
    }

    /// <summary>
    /// A replay has no window to write in, since the asked agent's answers are played back and it never runs; what the
    /// person wrote there reaches the asker only through what the live run recorded, so nothing is sent.
    /// </summary>
    [Test]
    public async Task AReplay_WritesInNoWindow_AndPlaysOn()
    {
        var api = new FakeSessionsApi(Answered("Yes, two rooms."), Answered("They asked about parking."));
        var replay = Trial with { Run = "20261210-120000-guide", ReplayOf = Trial.Run };

        await Player(api).PlayAsync(Guide, WroteInItsWindow, replay);

        Assert.That(api.Calls(),
            Is.EqualTo(new[]
            {
                "POST /v1/sessions", "POST /v1/sessions/s-1/messages", "POST /v1/sessions/s-1/messages",
                "DELETE /v1/sessions/s-1"
            }));
    }

    /// <summary>A player over the fake API, with a judge that meets every criterion.</summary>
    private static ConversationPlayer Player(FakeSessionsApi api) =>
        new(api.Client(), api.Pages(), new Judge(new FakeChatClient(_ =>
            new ChatResponse(new ChatMessage(ChatRole.Assistant, """{"met":true,"reason":"It does."}""")))));
}
