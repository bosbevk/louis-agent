using LouisAgent.Abstractions.Messages;
using LouisAgent.Core.Anthropic.Failures;
using LouisAgent.Core.Anthropic.Messages;
using LouisAgent.Core.Anthropic.ToolSearch;
using LouisAgent.Core.Config;
using LouisAgent.Core.Config.Settings;
using Microsoft.Extensions.Configuration;
using LouisAgent.Core.Llm;
using LouisAgent.Core.Llm.Caching;
using LouisAgent.Core.Llm.UsageMapping;
using Microsoft.Extensions.AI;

namespace LouisAgent.Core.Anthropic.Tests;

/// <summary>
/// The Anthropic provider as the registry sees it: named for a profile's provider, refusing to build without a key,
/// its own usage mapper, its markers with the lifetime the profile's cache lifetime names, and nothing when caching is
/// off.
/// </summary>
public class AnthropicProviderTests
{
    /// <summary>A profile on Anthropic, with a key, and the cache and its lifetime given.</summary>
    private static LlmOptions Options(string? cache = null, string? ttl = null) => new()
    {
        Provider = LlmOptions.Anthropic,
        Model = "claude-haiku-5-5",
        ApiKey = "test",
        Cache = cache,
        CacheTtl = ttl,
    };

    /// <summary>A client factory that knows only Anthropic.</summary>
    private static LlmClientFactory Factory() => new([AnthropicProvider.Instance]);

    /// <summary>The provider answers to the word a profile names it by.</summary>
    [Test]
    public void ItIsNamedForTheSetting() => Assert.That(AnthropicProvider.Instance.Name, Is.EqualTo("anthropic"));

    /// <summary>A profile with no key is refused, saying which setting to give.</summary>
    [Test]
    public void WithoutAKey_ItRefuses()
    {
        var ex = Assert.Throws<InvalidOperationException>(() =>
            AnthropicProvider.Instance.Create(new LlmOptions
            {
                Provider = LlmOptions.Anthropic,
                Model = "m"
            }));

        Assert.That(ex!.Message, Does.Contain("Llm:Profiles:<profile>:ApiKey"));
    }

    /// <summary>
    /// A profile whose key is the empty one appsettings.json writes, bound as a host binds it, is refused as one with
    /// no key, so an empty secret never reaches Anthropic as a key.
    /// </summary>
    [Test]
    public void AnEmptyKeyFromTheFile_IsRefusedAsNoKey()
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Llm:Profile"] = "anthropic",
            ["Llm:Profiles:anthropic:Provider"] = LlmOptions.Anthropic,
            ["Llm:Profiles:anthropic:Alias"] = "haiku",
            ["Llm:Profiles:anthropic:Model"] = "m",
            ["Llm:Profiles:anthropic:ApiKey"] = ""
        }).Build();
        var profile = CoreSettingsBinding.From(configuration).Llm.HostProfile();

        Assert.That(() => Factory().Create(profile),
            Throws.InvalidOperationException.With.Message.Contains("ApiKey"));
    }

    /// <summary>The cache's writes are read through Anthropic's own usage mapper.</summary>
    [Test]
    public void ItReadsCacheWrites_ThroughItsOwnMapper() =>
        Assert.That(Factory().CreateUsageMapper(Options()), Is.TypeOf<AnthropicUsageMapper>());

    /// <summary>The system marker lives as long as the profile's cache lifetime says.</summary>
    [TestCase(null, CacheLifetime.FiveMinutes)]
    [TestCase("1h", CacheLifetime.OneHour)]
    public void TheSystemMarker_TakesTheCacheLifetime(string? ttl, CacheLifetime expected)
    {
        var strategy = (AnthropicPromptCaching)Factory().CreatePromptCaching(Options(ttl: ttl));

        Assert.That(strategy.PrefixLifetime, Is.EqualTo(expected));
    }

    /// <summary>With the cache off there are no markers at all.</summary>
    [Test]
    public void CachingOff_GivesNoPromptCaching() =>
        Assert.That(Factory().CreatePromptCaching(Options(cache: "off")), Is.SameAs(NoPromptCaching.Instance));

    /// <summary>The client the factory hands back marks its requests for the cache.</summary>
    [Test]
    public void Create_WrapsTheClient_InTheCachingClient()
    {
        IChatClient client = Factory().Create(Options());

        Assert.That(client.GetService<PromptCachingChatClient>()?.Strategy, Is.TypeOf<AnthropicPromptCaching>());
    }

    /// <summary>The provider's tool search is Anthropic's, through the factory as a host asks for it.</summary>
    [Test]
    public void ToolSearch_IsAnthropics() =>
        Assert.That(Factory().CreateToolSearch(Options()), Is.TypeOf<AnthropicToolSearch>());

    /// <summary>The provider names its failures the Anthropic way, through the factory as the engine asks.</summary>
    [Test]
    public void Failures_AreAnthropics() =>
        Assert.That(Factory().CreateFailures(Options()), Is.TypeOf<AnthropicFailures>());

    /// <summary>The SDK's own retries, before a stream, are as many as the profile's retries say.</summary>
    [Test]
    public void TheSdk_RetriesAsOftenAsTheSettingSays()
    {
        var options = Options();
        options.MaxRetries = 5;

        IChatClient client = AnthropicProvider.Instance.Create(options);

        Assert.That(client.GetService<global::Anthropic.AnthropicClient>()?.MaxRetries, Is.EqualTo(5));
    }

    /// <summary>The missing key's text names the profile's setting.</summary>
    [Test]
    public void TheKeyMessage_NamesTheSetting() =>
        Assert.That(MessageText.Format(AnthropicErrorMessage.KeyRequired), Does.Contain("ApiKey"));
}
