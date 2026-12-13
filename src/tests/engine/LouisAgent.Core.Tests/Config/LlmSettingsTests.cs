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
            ("Profiles:ollama:Provider", "ollama"), ("Profiles:ollama:Alias", "llama"),
            ("Profiles:ollama:Model", "llama3.1"),
            ("Profiles:ollama:Endpoint", "http://ollama:11434"), ("Profiles:ollama:SupportsTools", "false"),
            ("Profiles:anthropic:Alias", "haiku"),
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
        var profile = BoundSettings.Llm(("Profiles:anthropic:Alias", "haiku"), ("Profiles:anthropic:ApiKey", ""),
            ("Profiles:anthropic:Endpoint", "  "),
            ("Profiles:anthropic:WorkspaceId", "")).Profiles["anthropic"];

        Assert.That((profile.ApiKey, profile.Endpoint, profile.WorkspaceId), Is.EqualTo(((string?)null,
            (string?)null, (string?)null)));
    }

    /// <summary>A profile named for the host that isn't among the profiles stops the start, naming it.</summary>
    [Test]
    public void AProfileNamedButNotGiven_StopsTheStart()
    {
        var error = Assert.Throws<OptionsValidationException>(() =>
            BoundSettings.Llm(("Profile", "ollama"), ("Profiles:anthropic:Alias", "haiku"),
                ("Profiles:anthropic:Model", "claude-haiku-5-5")))!;

        Assert.That(error.Message, Does.Contain("Llm:Profile").And.Contain("'ollama'").And.Contain("anthropic"));
    }

    /// <summary>A profile's name is a plain lower-case word, since chats and lookup agents name it.</summary>
    [TestCase("Ollama")]
    [TestCase("ollama_triage")]
    public void AProfileNameThatIsntPlain_StopsTheStart(string name)
    {
        var error = Assert.Throws<OptionsValidationException>(() =>
            BoundSettings.Llm(($"Profiles:{name}:Alias", "llama"), ($"Profiles:{name}:Model", "llama3.1")))!;

        Assert.That(error.Message, Does.Contain($"'{name}'").And.Contain("lowercase"));
    }

    /// <summary>A profile's setting that can't work stops the start, naming the profile and the value.</summary>
    [TestCase("Cache", "maybe")]
    [TestCase("CacheTtl", "2h")]
    [TestCase("MaxRetries", "-1")]
    public void AProfilesSettingThatCantWork_StopsTheStart(string key, string value)
    {
        var error = Assert.Throws<OptionsValidationException>(() =>
            BoundSettings.Llm(("Profiles:fast:Alias", "fast"), ($"Profiles:fast:{key}", value)))!;

        Assert.That(error.Message, Does.Contain("Llm:Profiles:fast").And.Contain(key == "MaxRetries" ? key : value));
    }

    /// <summary>
    /// A value of a profile the host doesn't run that can't be read stops the start naming its key, rather than the
    /// profile going missing.
    /// </summary>
    [TestCase("SupportsTools", "yes")]
    [TestCase("MaxRetries", "two")]
    [TestCase("Timeout", "10m")]
    public void AValueThatCantBeRead_OnAProfileTheHostDoesntRun_StopsTheStart_NamingTheKey(string key, string value) =>
        Assert.That(() => BoundSettings.Llm(("Profile", "main"), ("Profiles:main:Alias", "main"),
                ("Profiles:other:Alias", "other"), ($"Profiles:other:{key}", value)),
            Throws.Exception.With.Message.Contains($"Llm:Profiles:other:{key}"));

    /// <summary>A profile's alias is trimmed, as a model word the host names.</summary>
    [Test]
    public void AnAlias_IsTrimmed() =>
        Assert.That(BoundSettings.Llm(("Profiles:fast:Alias", "  haiku ")).Profiles["fast"].Alias, Is.EqualTo("haiku"));

    /// <summary>A profile with no alias, a blank one or one that isn't plain stops the start, naming its key.</summary>
    [TestCase(null)]
    [TestCase("")]
    [TestCase("  ")]
    [TestCase("Haiku")]
    [TestCase("claude haiku")]
    [TestCase("haiku_5")]
    public void AnAliasThatIsMissingOrNotPlain_StopsTheStart_NamingTheKey(string? alias)
    {
        var error = Assert.Throws<OptionsValidationException>(() =>
            BoundSettings.Llm(("Profiles:fast:Alias", alias), ("Profiles:fast:Model", "m")))!;

        Assert.That(error.Message, Does.Contain("Llm:Profiles:fast:Alias").And.Contain("lowercase"));
    }

    /// <summary>A plain alias, with letters, digits and dashes, starts.</summary>
    [Test]
    public void APlainAlias_Starts() =>
        Assert.That(BoundSettings.Llm(("Profiles:fast:Alias", "haiku-5")).Profiles["fast"].Alias,
            Is.EqualTo("haiku-5"));

    /// <summary>Two profiles on one alias and effort stop the start, naming both and the pair.</summary>
    [Test]
    public void TwoProfilesOnOnePair_StopTheStart_NamingBoth()
    {
        var error = Assert.Throws<OptionsValidationException>(() => BoundSettings.Llm(
            ("Profiles:one:Alias", "haiku"), ("Profiles:one:Thinking", "low"),
            ("Profiles:two:Alias", "haiku"), ("Profiles:two:Thinking", "low")))!;

        Assert.That(error.Message,
            Does.Contain("Llm:Profiles:one").And.Contain("Llm:Profiles:two").And.Contain("haiku at low"));
    }

    /// <summary>
    /// On Anthropic a low profile and an unset one on one alias are two pairs, but an unset one and a medium one are
    /// the same pair.
    /// </summary>
    [Test]
    public void OnAnthropic_AnUnsetEffortIsMedium_ForTheirPairs()
    {
        var apart = BoundSettings.Llm(("Profile", "one"), ("Profiles:one:Alias", "haiku"),
            ("Profiles:one:Thinking", "low"), ("Profiles:two:Alias", "haiku"));

        Assert.That(apart.Pairs().Text, Is.EqualTo("haiku at low (default), haiku at medium"));
        Assert.That(() => BoundSettings.Llm(("Profiles:one:Alias", "haiku"), ("Profiles:two:Alias", "haiku"),
                ("Profiles:two:Thinking", "medium")),
            Throws.TypeOf<OptionsValidationException>().With.Message.Contains("haiku at medium"));
    }
}
