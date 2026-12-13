using LouisAgent.Core.Config;
using LouisAgent.Core.Config.Choices;
using LouisAgent.Core.Llm;
using LouisAgent.Core.Tests.Config.Settings;
using Microsoft.Extensions.AI;

namespace LouisAgent.Core.Tests.Config;

/// <summary>
/// One model profile: what it is read as from its section, and what its words resolve to: tools, thinking, the
/// prompt cache and its lifetime, and the retries.
/// </summary>
public class LlmOptionsTests
{
    /// <summary>A profile's settings are read from its section, the provider in lower case.</summary>
    [Test]
    public void AProfilesSettings_AreRead_TheProviderInLowerCase()
    {
        var profile = BoundSettings.Llm(("Profiles:local:Provider", "Ollama"), ("Profiles:local:Alias", "local"),
            ("Profiles:local:Model", "qwen2.5-coder"), ("Profiles:local:Endpoint", "http://h:1"),
            ("Profiles:local:ApiKey", "k"), ("Profiles:local:SupportsTools", "false")).Profiles["local"];

        Assert.That((profile.Provider, profile.Model, profile.Endpoint, profile.ApiKey),
            Is.EqualTo(("ollama", "qwen2.5-coder", "http://h:1", "k")));
        Assert.That(profile.ResolveSupportsTools(), Is.False);
    }

    /// <summary>The cache, its lifetime and the retries are read from the profile's section.</summary>
    [Test]
    public void TheCacheAndTheRetries_AreRead()
    {
        var profile = BoundSettings.Llm(("Profiles:fast:Alias", "fast"), ("Profiles:fast:Cache", "off"),
            ("Profiles:fast:CacheTtl", "1h"),
            ("Profiles:fast:MaxRetries", "5")).Profiles["fast"];

        Assert.That((profile.ResolveCache(), profile.ResolveCacheTtl(), profile.MaxRetries),
            Is.EqualTo((false, CacheLifetime.OneHour, 5)));
    }

    /// <summary>A busy moment is asked again twice when the profile says nothing, the SDK's own number.</summary>
    [Test]
    public void TheRetries_AreTwo_WhenNoneIsGiven() =>
        Assert.That(BoundSettings.Llm(("Profiles:fast:Alias", "fast"), ("Profiles:fast:Model", "m"))
                .Profiles["fast"].MaxRetries,
            Is.EqualTo(LlmOptions.DefaultMaxRetries));

    /// <summary>The key is never in the profile as the log shows it.</summary>
    [Test]
    public void ToString_NeverContainsTheApiKey() =>
        Assert.That(new LlmOptions { ApiKey = "super-secret" }.ToString(), Does.Not.Contain("super-secret"));

    /// <summary>The model gets tools as given, else not for an Ollama model known to refuse them, else yes.</summary>
    [TestCase("ollama", "llama2", null, false)]
    [TestCase("ollama", "deepseek-r1:8b", null, false)]
    [TestCase("ollama", "qwen2.5-coder", null, false)]
    [TestCase("ollama", "llama3.1", null, true)]
    [TestCase("ollama", "llama2", true, true)]
    [TestCase("ollama", "qwen2.5-coder", true, true)]
    [TestCase("anthropic", "claude-haiku-4-5-20251001", null, true)]
    public void ResolveSupportsTools_UsesOverrideThenModelHeuristic(string provider, string model, bool? over,
        bool expected)
    {
        var profile = new LlmOptions
        {
            Provider = provider,
            Model = model,
            SupportsTools = over
        };

        Assert.That(profile.ResolveSupportsTools(), Is.EqualTo(expected));
    }

    /// <summary>Thinking is medium on Anthropic and off elsewhere, unless the profile names a level.</summary>
    [TestCase("anthropic", null, ReasoningEffort.Medium)]
    [TestCase("ollama", null, null)]
    [TestCase("anthropic", ThinkingEffort.Off, null)]
    [TestCase("anthropic", ThinkingEffort.High, ReasoningEffort.High)]
    [TestCase("ollama", ThinkingEffort.Low, ReasoningEffort.Low)]
    public void ResolveThinking_DefaultsPerProviderAndHonoursSetting(string provider, ThinkingEffort? setting,
        ReasoningEffort? expected)
    {
        var profile = new LlmOptions
        {
            Provider = provider,
            Thinking = setting
        };

        Assert.That(profile.ResolveThinking(), Is.EqualTo(expected));
    }

    /// <summary>Our effort is the profile's own, else medium on Anthropic and off elsewhere.</summary>
    [TestCase("anthropic", null, ThinkingEffort.Medium)]
    [TestCase("ollama", null, ThinkingEffort.Off)]
    [TestCase("anthropic", ThinkingEffort.Off, ThinkingEffort.Off)]
    [TestCase("ollama", ThinkingEffort.High, ThinkingEffort.High)]
    public void ResolveEffort_DefaultsPerProviderAndHonoursSetting(string provider, ThinkingEffort? setting,
        ThinkingEffort expected)
    {
        var profile = new LlmOptions
        {
            Provider = provider,
            Thinking = setting
        };

        Assert.That(profile.ResolveEffort(), Is.EqualTo(expected));
    }

    /// <summary>The prompt cache is on unless the profile turns it off.</summary>
    [TestCase(null, true)]
    [TestCase("on", true)]
    [TestCase("ON", true)]
    [TestCase("off", false)]
    [TestCase("false", false)]
    public void ResolveCache_OnUnlessOff(string? setting, bool expected) =>
        Assert.That(new LlmOptions { Cache = setting }.ResolveCache(), Is.EqualTo(expected));

    /// <summary>The cached prefix lives five minutes unless the profile asks for an hour.</summary>
    [TestCase(null, CacheLifetime.FiveMinutes)]
    [TestCase("5m", CacheLifetime.FiveMinutes)]
    [TestCase("1h", CacheLifetime.OneHour)]
    [TestCase("1H", CacheLifetime.OneHour)]
    public void ResolveCacheTtl_FiveMinutesUnlessAnHour(string? setting, CacheLifetime expected) =>
        Assert.That(new LlmOptions { CacheTtl = setting }.ResolveCacheTtl(), Is.EqualTo(expected));

    /// <summary>A cache word it doesn't take is refused, saying what it does take.</summary>
    [Test]
    public void CacheSettings_BadValues_SayWhatIsAllowed()
    {
        Assert.That(() => new LlmOptions { Cache = "maybe" }.ResolveCache(),
            Throws.ArgumentException.With.Message.Contain("Cache 'maybe'").And.Message.Contain("on or off"));
        Assert.That(() => new LlmOptions { CacheTtl = "10m" }.ResolveCacheTtl(),
            Throws.ArgumentException.With.Message.Contain("CacheTtl '10m'").And.Message.Contain("5m or 1h"));
    }
}
