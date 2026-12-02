using LouisAgent.Core.Config;
using LouisAgent.Core.Tests.Config.Settings;
using Microsoft.Extensions.Options;

namespace LouisAgent.Core.Tests.Config;

/// <summary>
/// The models' settings: every profile read from its own section of <c>Llm:Profiles</c>, the host running the one
/// <c>Llm:Profile</c> names, and a profile that can't work stopping the host before it serves, naming its key.
/// </summary>
public class LlmSettingsTests
{
    /// <summary>A profile is read from its own section, and the host runs the one named.</summary>
    [Test]
    public void AProfile_IsReadFromItsSection_AndTheHostRunsTheOneNamed()
    {
        var llm = BoundSettings.Llm(("Profile", "ollama"),
            ("Profiles:ollama:Provider", "ollama"), ("Profiles:ollama:Model", "llama3.1"),
            ("Profiles:ollama:Endpoint", "http://ollama:11434"), ("Profiles:ollama:SupportsTools", "false"),
            ("Profiles:anthropic:Model", "claude-haiku-5-5"), ("Profiles:anthropic:ApiKey", "sk-test"));

        var host = llm.HostProfile();

        Assert.That((host.Provider, host.Model, host.Endpoint, host.SupportsTools),
            Is.EqualTo(("ollama", "llama3.1", "http://ollama:11434", (bool?)false)));
        Assert.That(llm.Profiles.Keys, Is.EquivalentTo(new[] { "ollama", "anthropic" }));
        Assert.That(llm.Profiles["anthropic"].ApiKey, Is.EqualTo("sk-test"));
    }

    /// <summary>With no profile named, the host runs the model's defaults.</summary>
    [Test]
    public void NoProfileNamed_RunsTheDefaults()
    {
        var host = BoundSettings.Llm().HostProfile();

        Assert.That((host.Provider, host.Model), Is.EqualTo((LlmOptions.Anthropic, "claude-haiku-5-5")));
    }

    /// <summary>A blank value, as appsettings names a secret it doesn't hold, is none.</summary>
    [Test]
    public void ABlankValue_IsNone()
    {
        var profile = BoundSettings.Llm(("Profiles:anthropic:ApiKey", ""), ("Profiles:anthropic:Endpoint", "  "),
            ("Profiles:anthropic:WorkspaceId", "")).Profiles["anthropic"];

        Assert.That((profile.ApiKey, profile.Endpoint, profile.WorkspaceId), Is.EqualTo(((string?)null,
            (string?)null, (string?)null)));
    }

    /// <summary>A profile named for the host that isn't among the profiles stops the start, naming it.</summary>
    [Test]
    public void AProfileNamedButNotGiven_StopsTheStart()
    {
        var error = Assert.Throws<OptionsValidationException>(() =>
            BoundSettings.Llm(("Profile", "ollama"), ("Profiles:anthropic:Model", "claude-haiku-5-5")))!;

        Assert.That(error.Message, Does.Contain("Llm:Profile").And.Contain("'ollama'").And.Contain("anthropic"));
    }

    /// <summary>A profile's name is a plain lower-case word, since chats and lookup agents name it.</summary>
    [TestCase("Ollama")]
    [TestCase("ollama_triage")]
    public void AProfileNameThatIsntPlain_StopsTheStart(string name)
    {
        var error = Assert.Throws<OptionsValidationException>(() =>
            BoundSettings.Llm(($"Profiles:{name}:Model", "llama3.1")))!;

        Assert.That(error.Message, Does.Contain($"'{name}'").And.Contain("lowercase"));
    }

    /// <summary>A profile's setting that can't work stops the start, naming the profile and the value.</summary>
    [TestCase("Thinking", "sometimes")]
    [TestCase("Cache", "maybe")]
    [TestCase("CacheTtl", "2h")]
    [TestCase("MaxRetries", "-1")]
    public void AProfilesSettingThatCantWork_StopsTheStart(string key, string value)
    {
        var error = Assert.Throws<OptionsValidationException>(() =>
            BoundSettings.Llm(($"Profiles:fast:{key}", value)))!;

        Assert.That(error.Message, Does.Contain("Llm:Profiles:fast").And.Contain(key == "MaxRetries" ? key : value));
    }
}
