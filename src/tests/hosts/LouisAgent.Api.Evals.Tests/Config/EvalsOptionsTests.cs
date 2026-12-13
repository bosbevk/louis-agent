using LouisAgent.Api.Config;
using LouisAgent.Api.Evals.Config;
using LouisAgent.Api.Evals.Hosting;
using LouisAgent.Core.Config;
using LouisAgent.Core.Config.Choices;
using LouisAgent.Core.Config.Settings;
using LouisAgent.Core.Hosting.Builder;
using LouisAgent.Testing.Settings;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace LouisAgent.Api.Evals.Tests.Config;

/// <summary>
/// The evals' settings are the host's <c>Evals</c> section: where runs are kept, the judge's model and how long a
/// turn may take; and they ask the agent at the program's own address with the API's own key, within that time.
/// </summary>
public class EvalsOptionsTests
{
    /// <summary>The evals' section is recorded with its options type.</summary>
    [Test]
    public void TheEvalsSection_IsRecorded()
    {
        var agent = new LouisAgentBuilder();

        agent.Evals();

        Assert.That(Sections.BoundIn(agent.Services),
            Is.EqualTo(new[] { new BoundSection(EvalsOptions.Section, typeof(EvalsOptions)) }));
    }

    /// <summary>What the host sets is read; what it doesn't keeps its default.</summary>
    [Test]
    public void TheSettings_AreReadFromTheirSection()
    {
        var evals = Bound(("Evals:DataFolder", "/data"), ("Evals:TurnTime", "00:00:05"));

        Assert.That((evals.DataFolder, evals.JudgeModel, evals.TurnTime, evals.RunsFolder),
            Is.EqualTo(("/data", (string?)null, TimeSpan.FromSeconds(5), Path.Combine("/data", "evals", "runs"))));
    }

    /// <summary>With nothing set there is no folder to keep runs in, and a turn may take ten minutes.</summary>
    [Test]
    public void NothingSet_KeepsNoRuns_AndWaitsTenMinutes()
    {
        var evals = Bound();

        Assert.That((evals.DataFolder, evals.RunsFolder, evals.TurnTime),
            Is.EqualTo(((string?)null, (string?)null, TimeSpan.FromMinutes(10))));
    }

    /// <summary>
    /// The judge runs on its own profile, whatever the host runs: a host on Ollama is still judged on Anthropic's
    /// profile with its key, on the judge's model when one is named, else the profile's own.
    /// </summary>
    [TestCase("claude-opus-5-5", "claude-opus-5-5")]
    [TestCase(null, "claude-haiku-5-5")]
    public void TheJudge_RunsOnItsOwnProfile_NotTheHosts(string? judgeModel, string judgedOn)
    {
        var llm = OllamaHostBesideAnthropic();
        var evals = new EvalsOptions
        {
            JudgeProfile = "anthropic",
            JudgeModel = judgeModel
        };

        var judge = evals.JudgeLlm(llm);

        Assert.That((judge.Provider, judge.Model, judge.ApiKey, judge.Endpoint),
            Is.EqualTo(("anthropic", judgedOn, "the-key", (string?)null)));
    }

    /// <summary>
    /// The judge thinks as hard as its own setting says, whatever the agent's profile thinks; unset, its provider's
    /// default, which is medium on Anthropic.
    /// </summary>
    [TestCase(ThinkingEffort.High, ReasoningEffort.High)]
    [TestCase(null, ReasoningEffort.Medium)]
    public void TheJudge_ThinksAsItsOwnSettingSays_NotTheAgentsProfile(ThinkingEffort? judgeThinking,
        ReasoningEffort judgedAt)
    {
        var llm = OllamaHostBesideAnthropic();
        llm.Profiles["anthropic"].Thinking = ThinkingEffort.Low;
        var evals = new EvalsOptions
        {
            JudgeProfile = "anthropic",
            JudgeThinking = judgeThinking
        };

        var judge = evals.JudgeLlm(llm);

        Assert.That(judge.ResolveThinking(), Is.EqualTo(judgedAt));
    }

    /// <summary>With no profile named, the judge runs on the host's own, on its model unless one is named.</summary>
    [Test]
    public void NoJudgeProfile_JudgesOnTheHostsOwn()
    {
        var judge = new EvalsOptions().JudgeLlm(OllamaHostBesideAnthropic());

        Assert.That((judge.Provider, judge.Model), Is.EqualTo(("ollama", "qwen3:4b")));
    }

    /// <summary>A judge's profile the host doesn't list is refused, naming the setting and the ones it lists.</summary>
    [Test]
    public void AJudgeProfileNotListed_IsRefused_NamingIt()
    {
        var evals = new EvalsOptions { JudgeProfile = "antropic" };

        Assert.That(() => evals.JudgeLlm(OllamaHostBesideAnthropic()),
            Throws.InvalidOperationException.With.Message.Contains("Evals:JudgeProfile")
                .And.Message.Contains("antropic").And.Message.Contains("anthropic, ollama"));
    }

    /// <summary>A host that runs Ollama and lists Anthropic's profile beside it, with its key.</summary>
    private static LlmSettings OllamaHostBesideAnthropic()
    {
        var anthropic = new LlmOptions
        {
            Provider = "anthropic",
            Model = "claude-haiku-5-5",
            ApiKey = "the-key"
        };
        var ollama = new LlmOptions
        {
            Provider = "ollama",
            Model = "qwen3:4b",
            Endpoint = "http://127.0.0.1:11434"
        };
        return new LlmSettings
        {
            Profile = "ollama",
            Profiles = new Dictionary<string, LlmOptions>
            {
                ["anthropic"] = anthropic,
                ["ollama"] = ollama
            }
        };
    }

    /// <summary>The judge's thinking binds as an effort word, and empty is none.</summary>
    [TestCase("high", ThinkingEffort.High)]
    [TestCase("Off", ThinkingEffort.Off)]
    [TestCase("", null)]
    public void TheJudgesThinking_BindsAsAnEffort(string word, ThinkingEffort? expected) =>
        Assert.That(Bound(("Evals:JudgeThinking", word)).JudgeThinking, Is.EqualTo(expected));

    /// <summary>A judge's thinking that is no effort word stops the start, naming its key.</summary>
    [TestCase("  ")]
    [TestCase("none")]
    [TestCase("lots")]
    public void AJudgesThinkingThatIsNoEffort_StopsTheStart_NamingIt(string word) =>
        Assert.That(() => Bound(("Evals:JudgeThinking", word)),
            Throws.Exception.With.Message.Contains("Evals:JudgeThinking"));

    /// <summary>A turn time out of its range stops the start, naming its key.</summary>
    [Test]
    public void ATurnTimeOutOfRange_StopsTheStart_NamingIt() =>
        Assert.That(() => Bound(("Evals:TurnTime", "00:00:00")),
            Throws.TypeOf<OptionsValidationException>().With.Message.Contains("TurnTime"));

    /// <summary>
    /// The agent is asked at the program's own port on the loopback address, with the API's own key, and waited for
    /// as long as the host's turn time.
    /// </summary>
    [Test]
    public void TheAgent_IsAskedHere_WithTheApisKey_WithinTheTurnTime()
    {
        var services = new ServiceCollection();
        services.AddSingleton(new EvalsOptions { TurnTime = TimeSpan.FromSeconds(5) });
        services.AddSingleton(new ApiSettings { ApiKey = "the-apis-key" });
        services.AddSingleton<IServer>(new ListeningServer("http://+:8080"));
        using var provider = services.BuildServiceProvider();

        using var api = EvalsStartup.OwnApi(provider);

        Assert.That((api.BaseAddress, api.Timeout, api.DefaultRequestHeaders.GetValues("x-api-key").Single()),
            Is.EqualTo((new Uri("http://127.0.0.1:8080/"), TimeSpan.FromSeconds(5), "the-apis-key")));
    }

    /// <summary>The evals' settings as the part binds them from a configuration holding only those given.</summary>
    private static EvalsOptions Bound(params (string Key, string Value)[] settings)
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(settings.Select(s => new KeyValuePair<string, string?>(s.Key, s.Value)))
            .Build();
        var services = new ServiceCollection();
        services.AddSingleton<IConfiguration>(configuration);
        new LouisAgentBuilder(services, configuration).Evals();
        using var provider = services.BuildServiceProvider();
        return provider.GetRequiredService<EvalsOptions>();
    }

    /// <summary>A server that only says the address it listens on.</summary>
    private sealed class ListeningServer : IServer
    {
        /// <summary>A server listening on the address given.</summary>
        public ListeningServer(string address)
        {
            var addresses = new ServerAddressesFeature();
            addresses.Addresses.Add(address);
            Features.Set<IServerAddressesFeature>(addresses);
        }

        /// <summary>Its features, the listening address among them.</summary>
        public IFeatureCollection Features { get; } = new FeatureCollection();

        /// <summary>Never started.</summary>
        public Task StartAsync<TContext>(IHttpApplication<TContext> application, CancellationToken cancellationToken)
            where TContext : notnull => Task.CompletedTask;

        /// <summary>Never stopped.</summary>
        public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;

        /// <summary>Holds nothing.</summary>
        public void Dispose()
        {
        }
    }
}
