using LouisAgent.Api.Evals.Testing;
using LouisAgent.Core.Anthropic;
using LouisAgent.Core.Hosting;
using LouisAgent.Core.Web;
using LouisAgent.Evals.Files.Json;
using LouisAgent.Identities.Guide;
using LouisAgent.Site.Tests.Host.Agents;

namespace LouisAgent.Site.Tests.Guide.Evals;

/// <summary>
/// The guide's eval, replayed from the recordings kept in git: every fact of every turn is met, with no key and no
/// model. A change to the guide's prompt or its tools asks the recording something it doesn't hold, and this turns red
/// until a live run records again. A change to what a tool reads doesn't: the tools' answers are played back too.
/// </summary>
public class GuideEvalReplayTests
{
    /// <summary>Where the guide's eval recordings are kept, a folder of its own beside each other eval's.</summary>
    private static readonly string Recordings =
        Path.Combine(TestPaths.RepoRoot, "src", "site", "recordings", "evals", "guide");

    /// <summary>
    /// A docs folder with nothing in it: the replay plays back what the docs tools answered on the live run, so the
    /// guide must never need a doc here, or a docs edit would turn this red.
    /// </summary>
    private static readonly Lazy<string> NoDocs = new(() =>
        Directory.CreateTempSubdirectory("guide-no-docs-").FullName);

    /// <summary>
    /// The settings the site's container runs the guide with (its compose file and its tracked model settings), with
    /// an empty docs folder and a key that is never used, since nothing calls a model.
    /// </summary>
    private static readonly IReadOnlyDictionary<string, string> SiteSettings = new Dictionary<string, string>
    {
        ["Llm:Profile"] = "anthropic",
        ["Llm:Profiles:anthropic:Provider"] = "anthropic",
        ["Llm:Profiles:anthropic:Alias"] = "haiku",
        ["Llm:Profiles:anthropic:Model"] = "claude-haiku-5-5",
        ["Llm:Profiles:anthropic:Thinking"] = "low",
        ["Llm:Profiles:anthropic:ApiKey"] = "replay-only-never-sent",
        ["Agent:HostTimeZone"] = "Africa/Johannesburg",
        ["Agent:HostCulture"] = "en-ZA",
        ["Agent:StreamPace"] = "true",
        ["Packs:Leads:To"] = "louismarais0@gmail.com",
        ["Packs:Leads:From"] = "guide@louis-agent.dev",
        ["Packs:Leads:ApiKey"] = "replay-only-never-sent",
        ["Api:Door:Identities:0"] = "louis-agent-guide",
        ["Api:Door:Identities:1"] = "seemeeu-guesthouse",
        ["Api:Door:Identities:2"] = "wheatfield-kitchen",
        ["Api:Door:Identities:3"] = "koringland-attorneys",
        ["Api:Door:SessionsPerDay"] = "50",
        ["Agent:AgentPeers:self"] = "http://localhost:8080",
        ["Agent:PeerKeys:self"] = "replay-only-never-sent",
        ["Packs:Docs:Root"] = NoDocs.Value,
        ["Agent:PricesFile"] = Path.Combine(TestPaths.RepoRoot, "src", "site", "config", "prices.json"),
        ["Agent:RatesFile"] = Path.Combine(TestPaths.RepoRoot, "src", "site", "config", "rates.json")
    };

    /// <summary>What the site's program composes besides its catalogue: the web and its one model provider.</summary>
    private static readonly HostServices Services = new(WebAccess.Create, Providers: [AnthropicProvider.Instance]);

    /// <summary>
    /// Every fact of every turn of the guide's eval is met in the replay, and every conversation of the eval is
    /// replayed, over no docs at all: the baseline's first repeat of each is kept, so a conversation with no recording
    /// fails here, and so does one whose tools' answers weren't recorded.
    /// </summary>
    [Test]
    public async Task TheGuidesEval_ReplayedFromItsRecordings_MeetsEveryFact_InEveryConversation_OverNoDocs()
    {
        var replayed = await EvalReplay.AssertFactsMetAsync(SiteCatalogue.FromEnvironment, Services, SiteSettings,
            "guide", Recordings);

        using var file = new StreamReader(new GuideIdentity().Prompts
            .GetFileInfo("agents/louis-agent-guide/guide.eval.json").CreateReadStream());
        var every = EvalFileReader.Read(file.ReadToEnd()).Conversations.Select(conversation => conversation.Id);
        Assert.That(replayed, Is.EqualTo(every));
    }
}
