using LouisAgent.Core.Config;
using LouisAgent.Core.Hosting.SessionLlms;
using LouisAgent.Core.Llm;
using LouisAgent.Core.Tests.Config.Settings;
using Microsoft.Extensions.AI;

namespace LouisAgent.Core.Tests.Hosting.SessionLlms;

/// <summary>
/// The models a chat may name are the profiles in <c>Llm:Profiles</c>, each built from its own section alone, so the
/// host's own model and every other profile stay as they were.
/// </summary>
public class SessionLlmLoaderTests
{
    /// <summary>Every profile is a model a chat may name, each built from its own settings.</summary>
    [Test]
    public void EveryProfile_IsAModelAChatMayName_BuiltFromItsOwnSection()
    {
        // The host runs Claude with thinking on; none of that belongs to the local profile.
        var llm = BoundSettings.Llm(("Profile", "anthropic"),
            ("Profiles:anthropic:Alias", "haiku"),
            ("Profiles:anthropic:Model", "claude-haiku-5-5"), ("Profiles:anthropic:Thinking", "high"),
            ("Profiles:ollama-puls:Provider", "ollama"), ("Profiles:ollama-puls:Alias", "qwen"),
            ("Profiles:ollama-puls:Model", "qwen3:4b-instruct-2507-q4_K_M"),
            ("Profiles:ollama-puls:Endpoint", "http://host.docker.internal:11434"));
        var factory = new RecordingFactory();

        var models = SessionLlmLoader.Load(llm, factory);

        Assert.That(models.Select(model => model.Name), Is.EquivalentTo(new[] { "anthropic", "ollama-puls" }));
        var local = factory.Built.Single(profile => profile.Provider == LlmOptions.Ollama);
        Assert.That((local.Model, local.Endpoint),
            Is.EqualTo(("qwen3:4b-instruct-2507-q4_K_M", "http://host.docker.internal:11434")));
        Assert.That(models.Single(model => model.Name == "ollama-puls").Thinking, Is.Null,
            "the host's thinking isn't the local profile's");
    }

    /// <summary>A profile's key is its own secret, read from its own section.</summary>
    [Test]
    public void AProfile_TakesItsOwnKey()
    {
        var factory = new RecordingFactory();

        SessionLlmLoader.Load(BoundSettings.Llm(("Profiles:sonnet:Alias", "sonnet"),
            ("Profiles:sonnet:Model", "claude-sonnet-5-5"),
            ("Profiles:sonnet:ApiKey", "sk-test")), factory);

        Assert.That(factory.Built.Single().ApiKey, Is.EqualTo("sk-test"));
    }

    /// <summary>With no profiles there is no model a chat may name.</summary>
    [Test]
    public void NoProfiles_IsNoModelAChatMayName() =>
        Assert.That(SessionLlmLoader.Load(BoundSettings.Llm(), new RecordingFactory()), Is.Empty);

    /// <summary>A lookup agent model that is neither a known profile nor the instance's own stops start-up.</summary>
    [Test]
    public void ALookupAgentModel_ThatIsntAProfileOrTheInstance_StopsStartUp()
    {
        var llm = BoundSettings.Llm(("Profile", "ollama-puls"), ("Profiles:ollama-puls:Provider", "ollama"),
            ("Profiles:ollama-puls:Alias", "puls"));
        var agent = new AgentOptions
        {
            LookupLlms = new Dictionary<string, IReadOnlyList<string>> { ["*"] = ["ollama-puls", "gpt-local"] }
        };
        var known = new AgentOptions
        {
            LookupLlms = new Dictionary<string, IReadOnlyList<string>> { ["*"] = ["instance", "ollama-puls"] }
        };

        var ex = Assert.Throws<SessionLlmException>(() => SessionLlmLoader.CheckLookupLlms(agent, llm))!;

        Assert.That(ex.Message, Does.Contain("gpt-local").And.Contain("ollama-puls").And.Contain("instance"));
        Assert.DoesNotThrow(() => SessionLlmLoader.CheckLookupLlms(known, llm));
    }

    /// <summary>
    /// A lookup agent given a profile needs the host to name its own profile, since the lookup opens on a pair; the
    /// instance's own model needs none.
    /// </summary>
    [Test]
    public void ALookupAgentProfile_OnAHostThatNamesNoProfile_StopsStartUp_ButTheInstanceDoesNot()
    {
        var llm = BoundSettings.Llm(("Profiles:ollama-puls:Provider", "ollama"),
            ("Profiles:ollama-puls:Alias", "puls"));
        var profiled = new AgentOptions
        {
            LookupLlms = new Dictionary<string, IReadOnlyList<string>> { ["cook-lookup"] = ["ollama-puls"] }
        };
        var instance = new AgentOptions
        {
            LookupLlms = new Dictionary<string, IReadOnlyList<string>> { ["*"] = ["instance"] }
        };

        var ex = Assert.Throws<SessionLlmException>(() => SessionLlmLoader.CheckLookupLlms(profiled, llm))!;

        Assert.That(ex.Message,
            Does.Contain("Agent:LookupLlms:cook-lookup").And.Contain("ollama-puls").And.Contain("Llm:Profile"));
        Assert.DoesNotThrow(() => SessionLlmLoader.CheckLookupLlms(instance, llm));
    }

    /// <summary>Records the settings each client was built from; the client itself is a stand-in.</summary>
    private sealed class RecordingFactory : ILlmClientFactory
    {
        /// <summary>The settings each client was built from, in order.</summary>
        public List<LlmOptions> Built { get; } = [];

        /// <summary>Records the settings and hands back a fake model.</summary>
        public IChatClient Create(LlmOptions options)
        {
            Built.Add(options);
            return new FakeChatClient();
        }
    }
}
