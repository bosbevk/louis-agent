using System.Text.Json.Nodes;
using LouisAgent.Core.Config;
using LouisAgent.Core.Config.Settings;
using LouisAgent.Testing.Settings;

namespace LouisAgent.Core.Tests.Config.Settings;

/// <summary>
/// A program's appsettings.json, written from its options: the model profiles keep the names and values the file holds,
/// each written with every key a model's settings have, and a key they don't have fails.
/// </summary>
public class AppSettingsDefaultsTests
{
    /// <summary>The models' section, as core binds it.</summary>
    private static readonly BoundSection[] Models = [new(CoreSettingsBinding.LlmSection, typeof(LlmSettings))];

    /// <summary>
    /// Written again, a profile keeps the model the file was given by hand and the profile the host runs, and gains
    /// every key it was missing at its default, a secret empty.
    /// </summary>
    [Test]
    public void Regenerating_KeepsAHandChangedModel_AndAddsAMissingKey()
    {
        var kept = JsonNode.Parse("""
                                  { "Llm": { "Profile": "ollama", "Profiles": { "ollama": { "Provider": "ollama", "Model": "llama3.1" } } } }
                                  """) as JsonObject;

        var file = JsonNode.Parse(AppSettingsDefaults.Render(Models, kept))!;
        var ollama = file["Llm"]!["Profiles"]!["ollama"]!;

        Assert.Multiple(() =>
        {
            Assert.That(file["Llm"]!["Profile"]!.GetValue<string>(), Is.EqualTo("ollama"));
            Assert.That(ollama["Model"]!.GetValue<string>(), Is.EqualTo("llama3.1"));
            Assert.That(ollama["MaxRetries"]!.GetValue<decimal>(), Is.EqualTo(LlmOptions.DefaultMaxRetries));
            Assert.That(ollama["ApiKey"]!.GetValue<string>(), Is.Empty);
        });
    }

    /// <summary>A key a model's settings don't have stops the file being written, naming profile and key.</summary>
    [Test]
    public void AnUnknownKeyInAProfile_Fails_NamingTheProfileAndTheKey()
    {
        var kept = JsonNode.Parse("""
                                  { "Llm": { "Profiles": { "ollama": { "Modle": "llama3.1" } } } }
                                  """) as JsonObject;

        Assert.That(() => AppSettingsDefaults.Render(Models, kept),
            Throws.InvalidOperationException.With.Message.Contains("ollama").And.Message.Contains("Modle"));
    }
}
