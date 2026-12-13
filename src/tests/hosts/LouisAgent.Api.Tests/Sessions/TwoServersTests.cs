using LouisAgent.Abstractions.Sessions;
using LouisAgent.Core.Config;
using LouisAgent.Core.Config.Limits;
using LouisAgent.Core.Config.Models;
using LouisAgent.Core.Delegation.Agents;
using LouisAgent.Core.Usage.Records;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.AI;

namespace LouisAgent.Api.Tests.Sessions;

/// <summary>
/// An agent asks an agent on another server: the partner is a real API host with its own
/// key, its identities and a model, reached through its whole HTTP pipeline; the asker is core's <c>AskAgent</c>, as
/// a host's engine builds it, with the partner's address and key. A chat held to the default stays held on the partner
/// too. No model costs anything here.
/// </summary>
public class TwoServersTests
{
    /// <summary>The partner's own key.</summary>
    private const string PartnerKey = "partner-key";

    /// <summary>The partner's shop: an identity in its own voice.</summary>
    private static readonly FakeIdentity Shop = new("shop", voice: TestAgent.OtherVoice);

    /// <summary>The asker on this side, who may ask the partner's shop and a bakery it doesn't have.</summary>
    private static readonly FakeIdentity Guide = new("guide", calls: ["partner:shop", "partner:bakery"]);

    /// <summary>
    /// This server's pairs, with qwen at off the one it runs, so its own hold lets an ask on qwen at off go out and
    /// only the partner, whose default is haiku at low, can refuse it.
    /// </summary>
    private static readonly ModelPairs QwenHere = new LlmSettings
    {
        Profile = "ollama",
        Profiles = TestModels.HaikuAndQwen().Profiles
    }.Pairs();

    /// <summary>
    /// The partner's server: its key, its shop, its own models with haiku at low the one it runs, and a model that
    /// says when the shop is open, unless the test gives its own.
    /// </summary>
    private static WebApplication Partner(IChatClient? model = null) =>
        ApiTestHost.Build(PartnerKey, moreIdentities: [Shop], llm: TestModels.HaikuAndQwen(),
            model: model ?? new FakeChatClient(_ => OpenUntilFive()));

    /// <summary>The shop's answer.</summary>
    private static ChatResponse OpenUntilFive() => new(new ChatMessage(ChatRole.Assistant, "Open until five."));

    /// <summary>
    /// Asks the partner as the guide would, with this key for the partner, on the partner's own pair unless the test
    /// names another or none, in a turn held to the default when the test says.
    /// </summary>
    private static async Task<string> AskAsync(WebApplication partner, string address, string key,
        string? model = "haiku", string? effort = "low", bool held = false)
    {
        var tools = new AskAgentTools(new Dictionary<string, Uri> { ["partner"] = new("http://partner.test/") },
            [Guide], "own-key", new DelegationLimits(), http: new HttpClient(partner.GetTestServer().CreateHandler()),
            peerKeys: new Dictionary<string, string> { ["partner"] = key }, pairs: QwenHere);
        using var _ = TurnIdentity.Use(TurnIdentity.Of(Guide) with { HeldToTheDefault = held });
        return await tools.AskAgent(address, "When are you open today?", model, effort);
    }

    /// <summary>
    /// A held turn's ask off the partner's default is refused by the partner, naming its default, and nothing runs
    /// there, even though this server's own default let the ask go out.
    /// </summary>
    [Test]
    public async Task AHeldTurn_AskingOffThePartnersDefault_IsRefusedThere_AndNothingRuns()
    {
        var model = new FakeChatClient(_ => OpenUntilFive());
        await using var partner = Partner(model);
        await partner.StartAsync();

        string answer = await AskAsync(partner, "partner:shop", PartnerKey, "qwen", "off", held: true);

        Assert.Multiple(() =>
        {
            Assert.That(answer, Does.StartWith("Error").And.Contain("Only the operator").And.Contain("haiku at low"));
            Assert.That(model.Requests, Is.Empty);
        });
    }

    /// <summary>
    /// A held turn's ask that names no pair runs on the partner's default, and the partner's turn is held too, so the
    /// agents it asks in turn stay on the default.
    /// </summary>
    [Test]
    public async Task AHeldTurn_AskingWithNoPair_RunsHeldOnThePartner()
    {
        TurnIdentity? seen = null;
        var model = new FakeChatClient(_ =>
        {
            seen = TurnIdentity.Current;
            return OpenUntilFive();
        });
        await using var partner = Partner(model);
        await partner.StartAsync();

        string answer = await AskAsync(partner, "partner:shop", PartnerKey, null, null, held: true);

        Assert.Multiple(() =>
        {
            Assert.That(answer, Does.Contain("Open until five."));
            Assert.That(seen?.HeldToTheDefault, Is.True);
        });
    }

    /// <summary>An operator's turn may ask the partner off its default, and the partner answers on that pair.</summary>
    [Test]
    public async Task AnOperatorsTurn_AsksThePartnerOffItsDefault()
    {
        TurnIdentity? seen = null;
        var model = new FakeChatClient(_ =>
        {
            seen = TurnIdentity.Current;
            return OpenUntilFive();
        });
        await using var partner = Partner(model);
        await partner.StartAsync();

        string answer = await AskAsync(partner, "partner:shop", PartnerKey, "qwen", "off");

        Assert.Multiple(() =>
        {
            Assert.That(answer, Does.Contain("Open until five."));
            Assert.That(seen?.HeldToTheDefault, Is.False);
        });
    }

    /// <summary>With the partner's key the shop is found in its identities and answers in its own session.</summary>
    [Test]
    public async Task WithThePartnersKey_TheShopAnswers()
    {
        await using var partner = Partner();
        await partner.StartAsync();

        string answer = await AskAsync(partner, "partner:shop", PartnerKey);

        Assert.That(answer, Does.StartWith("<outside-text kind=\"agent-answer\" name=\"partner:shop\" ")
            .And.Contain("\">\nOpen until five.\n</outside-text").And.Contain("Answered by partner:shop"));
    }

    /// <summary>
    /// An agent asked in a turn that has a cause runs its own turn on the partner under that cause, and one asked in a
    /// turn with none runs with none.
    /// </summary>
    [TestCase("nightly-check")]
    [TestCase(null)]
    public async Task AnAgentAskedInATurn_RunsUnderTheTurnsCause(string? cause)
    {
        var seen = new List<string?>();
        var model = new FakeChatClient(_ =>
        {
            seen.Add(UsageScope.Current?.Tags.Cause);
            return OpenUntilFive();
        });
        await using var partner = Partner(model);
        await partner.StartAsync();

        using (UsageScope.Begin(tags: new UsageTags(null, null, null, Cause: cause)))
            await AskAsync(partner, "partner:shop", PartnerKey);

        Assert.That(seen, Is.EqualTo(new[] { cause }));
    }

    /// <summary>A key the partner doesn't take says so, and nothing is asked.</summary>
    [Test]
    public async Task AWrongKey_SaysTheKeyWasRefused()
    {
        await using var partner = Partner();
        await partner.StartAsync();

        Assert.That(await AskAsync(partner, "partner:shop", "not-the-key"),
            Does.StartWith("Error").And.Contain("refused this server's key"));
    }

    /// <summary>An agent the partner doesn't have is refused, naming the ones it does.</summary>
    [Test]
    public async Task AnAgentThePartnerDoesntHave_IsRefused()
    {
        await using var partner = Partner();
        await partner.StartAsync();

        Assert.That(await AskAsync(partner, "partner:bakery", PartnerKey),
            Does.StartWith("Error").And.Contain("bakery").And.Contain("shop"));
    }
}
