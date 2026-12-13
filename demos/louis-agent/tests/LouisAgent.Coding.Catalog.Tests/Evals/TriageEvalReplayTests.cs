using LouisAgent.Api.Evals.Testing;
using LouisAgent.Core.Anthropic;
using LouisAgent.Core.Hosting;
using LouisAgent.Core.Web;
using LouisAgent.Evals.Files.Json;
using LouisAgent.Identities.Triage;

namespace LouisAgent.Coding.Tests.Evals;

/// <summary>
/// The triage manager's eval, replayed from the recordings kept in git: every fact of every turn is met, the routing
/// facts among them, with no key and no model. The roles' tools are played back too, so the replay reads nothing of
/// the sample and writes no run of its own anywhere but a temp folder.
/// </summary>
public class TriageEvalReplayTests
{
    /// <summary>Where the triage team's eval recordings are kept.</summary>
    private static readonly string Recordings =
        Path.Combine(TestPaths.RepoRoot, "demos", "louis-agent", "recordings", "evals", "triage");

    /// <summary>A temp folder for what the triage pack keeps, so a replay writes nothing in the repo.</summary>
    private static readonly Lazy<string> Kept = new(() =>
        Directory.CreateTempSubdirectory("triage-replay-").FullName);

    /// <summary>
    /// The settings the demo's API container runs the team with (its compose service and the tracked model settings),
    /// with the pack's folders in a temp folder and keys that are never used, since nothing calls a model.
    /// </summary>
    private static readonly IReadOnlyDictionary<string, string> DemoSettings = new Dictionary<string, string>
    {
        ["Llm:Profile"] = "anthropic",
        ["Llm:Profiles:anthropic:Provider"] = "anthropic",
        ["Llm:Profiles:anthropic:Alias"] = "haiku",
        ["Llm:Profiles:anthropic:Model"] = "claude-haiku-5-5",
        ["Llm:Profiles:anthropic:ApiKey"] = "replay-only-never-sent",
        ["Agent:WorkspaceRoot"] = TestPaths.RepoRoot,
        ["Packs:Docs:Root"] = TestPaths.RepoRoot,
        ["Packs:Leads:To"] = "louismarais0@gmail.com",
        ["Packs:Leads:From"] = "guide@louis-agent.dev",
        ["Packs:Triage:Runs"] = Path.Combine(Kept.Value, "runs"),
        ["Packs:Triage:People"] = Path.Combine(Kept.Value, "people"),
        ["Packs:Triage:Departments"] =
            Path.Combine(TestPaths.RepoRoot, "demos", "louis-agent", "config", "departments.yaml"),
        ["Api:Door:Identities:0"] = "louis-agent-guide",
        ["Agent:AgentPeers:self"] = "http://localhost:8080",
        ["Agent:PeerKeys:self"] = "replay-only-never-sent",
        ["OPEN_SESSIONS_PER_DAY"] = "50",
        ["Agent:PricesFile"] = Path.Combine(TestPaths.RepoRoot, "demos", "louis-agent", "config", "prices.json"),
        ["Agent:RatesFile"] = Path.Combine(TestPaths.RepoRoot, "demos", "louis-agent", "config", "rates.json")
    };

    /// <summary>
    /// What the demo's program composes besides its catalogue: the web, the team's provider and the demo's rule for
    /// its tools.
    /// </summary>
    private static readonly HostServices Services = new(WebAccess.Create, Providers: [AnthropicProvider.Instance],
        Approvals: AskBeforePush.Instance);

    /// <summary>
    /// Every fact of every turn of the triage manager's eval is met in the replay, and every conversation of the eval
    /// is replayed, so a conversation with no recording fails here.
    /// </summary>
    [Test]
    public async Task TheTriageEval_ReplayedFromItsRecordings_MeetsEveryFact_InEveryConversation()
    {
        // The catalogue the project's prompts were registered from: a new one would bring its prompts again after
        // the first was read, which the engine refuses; the tools are played back, so its settings reach nothing.
        var replayed = await EvalReplay.AssertFactsMetAsync(() => CodingPrompts.Catalog, Services, DemoSettings,
            "triage", Recordings);

        using var file = new StreamReader(new TriageIdentity().Prompts.GetFileInfo("agents/triage/triage.eval.json")
            .CreateReadStream());
        var every = EvalFileReader.Read(file.ReadToEnd()).Conversations.Select(conversation => conversation.Id);
        Assert.That(replayed, Is.EqualTo(every));
    }
}
