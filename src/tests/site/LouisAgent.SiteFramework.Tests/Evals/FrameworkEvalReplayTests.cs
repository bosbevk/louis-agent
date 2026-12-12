using LouisAgent.Agents.Framework;
using LouisAgent.Api.Evals.Testing;
using LouisAgent.Core.Anthropic;
using LouisAgent.Core.Agent.Catalog;
using LouisAgent.Core.Hosting;
using LouisAgent.Core.Hosting.Builder;
using LouisAgent.Core.Web;
using LouisAgent.Evals.Files.Json;
using LouisAgent.Identities.Framework;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace LouisAgent.SiteFramework.Tests.Evals;

/// <summary>
/// The framework Orbi's eval, replayed from the recordings kept in git: every fact of every turn is met, with no
/// key and no model, and over no docs, since the tools' answers are played back too. A change to its
/// prompt or its tools asks the recording something it doesn't hold, and this turns red until a live run records
/// again.
/// </summary>
public class FrameworkEvalReplayTests
{
    /// <summary>Where the framework Orbi's eval recordings are kept, a folder of its own beside the guide's.</summary>
    private static readonly string Recordings =
        Path.Combine(TestPaths.RepoRoot, "src", "site", "recordings", "evals", "framework");

    /// <summary>A docs folder with nothing in it: the replay must never need a doc.</summary>
    private static readonly Lazy<string> NoDocs = new(() =>
        Directory.CreateTempSubdirectory("framework-no-docs-").FullName);

    /// <summary>
    /// The settings the framework site's container runs Orbi with (its compose service and the tracked model
    /// settings), with an empty docs folder and a key that is never used, since nothing calls a model.
    /// </summary>
    private static readonly IReadOnlyDictionary<string, string> FrameworkSettings = new Dictionary<string, string>
    {
        ["Llm:Profile"] = "anthropic",
        ["Llm:Profiles:anthropic:Provider"] = "anthropic",
        ["Llm:Profiles:anthropic:Alias"] = "haiku",
        ["Llm:Profiles:anthropic:Model"] = "claude-haiku-5-5",
        ["Llm:Profiles:anthropic:Thinking"] = "low",
        ["Llm:Profiles:anthropic:ApiKey"] = "replay-only-never-sent",
        ["Agent:StreamPace"] = "true",
        ["Api:Door:Identities:0"] = "louis-agent-framework",
        ["Api:Door:SessionsPerDay"] = "20",
        ["Packs:Docs:Root"] = NoDocs.Value,
        ["Agent:PricesFile"] = Path.Combine(TestPaths.RepoRoot, "src", "site", "config", "prices.json"),
        ["Agent:RatesFile"] = Path.Combine(TestPaths.RepoRoot, "src", "site", "config", "rates.json")
    };

    /// <summary>
    /// The catalogue the framework site's program builds: the framework Orbi with one line, its docs pack's settings
    /// read from the environment, as the host reads them.
    /// </summary>
    private static AgentCatalog FrameworkCatalogue()
    {
        var configuration = new ConfigurationBuilder().AddEnvironmentVariables().Build();
        return new LouisAgentBuilder(new ServiceCollection(), configuration).AddFrameworkOrbi().BuildCatalog();
    }

    /// <summary>What the framework site's program composes besides its catalogue: the web and one provider.</summary>
    private static readonly HostServices Services = new(WebAccess.Create, Providers: [AnthropicProvider.Instance]);

    /// <summary>
    /// Every fact of every turn of the framework Orbi's eval is met in the replay, and every conversation of the eval
    /// is replayed, so a conversation with no recording fails here.
    /// </summary>
    [Test]
    public async Task TheFrameworksEval_ReplayedFromItsRecordings_MeetsEveryFact_InEveryConversation_OverNoDocs()
    {
        var replayed = await EvalReplay.AssertFactsMetAsync(FrameworkCatalogue, Services, FrameworkSettings,
            "framework", Recordings);

        using var file = new StreamReader(new FrameworkIdentity().Prompts
            .GetFileInfo("agents/louis-agent-framework/framework.eval.json").CreateReadStream());
        var every = EvalFileReader.Read(file.ReadToEnd()).Conversations.Select(conversation => conversation.Id);
        Assert.That(replayed, Is.EqualTo(every));
    }
}
