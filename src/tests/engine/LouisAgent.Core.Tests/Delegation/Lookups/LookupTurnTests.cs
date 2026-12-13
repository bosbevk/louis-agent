using LouisAgent.Core.Sessions.Replay;
using LouisAgent.Core.Usage.Records;
using System.Text.Json;
using LouisAgent.Abstractions.Sessions;
using LouisAgent.Core.Config.Choices;
using static LouisAgent.Core.Tests.Delegation.Lookups.LookupPeer;

namespace LouisAgent.Core.Tests.Delegation.Lookups;

/// <summary>
/// What a lookup agent inherits from the turn that asked it: whether it is held to the default model, the cause the
/// turn ran for and the trial it records into. The peer is a stub: no network, no model.
/// </summary>
public class LookupTurnTests
{
    /// <summary>
    /// A turn held to the default opens its lookup agent held too, so the host that answers keeps it there; a turn
    /// that isn't held sends no mark.
    /// </summary>
    [TestCase(true)]
    [TestCase(false)]
    public async Task AHeldTurn_OpensItsLookupAgentHeld(bool held)
    {
        var creates = new List<JsonDocument>();

        using (CooksTurn())
        using (TurnIdentity.Use(TurnIdentity.Of(Testprod) with { HeldToTheDefault = held }))
            await Tools(Peer(creates)).AskLookupAgent(Address, "FetchUrl", "a page");

        var body = creates.Single().RootElement;
        bool sentHeld = body.TryGetProperty("default_pair_only", out var mark) && mark.GetBoolean();
        Assert.That(sentHeld, Is.EqualTo(held));
    }

    /// <summary>
    /// A lookup agent's message carries the cause of the turn that asked, like every other ask's; a turn with no
    /// cause sends none.
    /// </summary>
    [TestCase("nightly-check")]
    [TestCase(null)]
    public async Task TheMessage_CarriesTheCauseOfTheTurn_WhenItHasOne(string? cause)
    {
        var handler = Peer([]);

        using (CooksTurn())
        using (UsageScope.Begin(host: "api", session: "sess_cook", turn: 2,
                   tags: new UsageTags(null, null, null, Cause: cause)))
            await Tools(handler).AskLookupAgent(Address, "FetchUrl", "a page");

        using var sent = JsonDocument.Parse(
            handler.Requests.Single(request => request.Url.EndsWith("/messages")).Body!);
        string? carried = sent.RootElement.TryGetProperty("cause", out var found) ? found.GetString() : null;
        Assert.That(carried, Is.EqualTo(cause));
    }

    /// <summary>
    /// A turn held to the default whose lookup agent runs on another of the host's pairs is refused, naming the
    /// lookup agent and its pair, and nothing is sent.
    /// </summary>
    [Test]
    public async Task AHeldTurn_ALookupAgentOffTheDefault_IsRefused_WithoutANetworkCall()
    {
        var creates = new List<JsonDocument>();
        var handler = Peer(creates);
        var cascade = new Dictionary<string, IReadOnlyList<string>> { ["*"] = ["anthropic"] };
        string answer;

        using (CooksTurn())
        using (TurnIdentity.Use(TurnIdentity.Of(Testprod) with { HeldToTheDefault = true }))
            answer = await Tools(handler, cascade).AskLookupAgent(Address, "FetchUrl", "a page");

        Assert.Multiple(() =>
        {
            Assert.That(answer, Is.EqualTo($"""
                                            Error: '{Address}' runs on 'haiku at low', and in this chat agents run only on this server's default, so nothing was asked.
                                            """));
            Assert.That(handler.Requests, Is.Empty);
        });
    }

    /// <summary>A lookup agent records into, or replays from, its chat's own trial; with no trial it gets
    /// none.</summary>
    [Test]
    public async Task TheReplay_GoesToTheLookupAgent_AsTheParentsOwnTrial_AndNoneWhenThereIsNone()
    {
        // A lookup agent that reads a page records into, or replays from, the trial of the chat it works for.
        var withReplay = new List<JsonDocument>();
        using (SessionReplay.Use(new SessionReplay(WebReplayMode.Replay,
                   SampleMode.Fill("run_1:<ModeBeta>:1/bobotie"), Model: false)))
        using (CooksTurn())
            await Tools(Peer(withReplay))
                .AskLookupAgent(Address, "FetchUrl", "https://shop.test/mince; beef mince 500 g; Stellenbosch");
        var without = new List<JsonDocument>();
        using (CooksTurn())
            await Tools(Peer(without))
                .AskLookupAgent(Address, "FetchUrl", "https://shop.test/mince; beef mince 500 g; Stellenbosch");

        var replay = withReplay.Single().RootElement.GetProperty("replay");
        Assert.That(
            (replay.GetProperty("web").GetString(), replay.GetProperty("of").GetString(),
                replay.GetProperty("model").GetBoolean()),
            Is.EqualTo(("replay", SampleMode.Fill("run_1:<ModeBeta>:1/bobotie"), false)));
        Assert.That(
            without.Single().RootElement.TryGetProperty("replay", out var none) &&
            none.ValueKind == JsonValueKind.Object, Is.False);
    }
}
