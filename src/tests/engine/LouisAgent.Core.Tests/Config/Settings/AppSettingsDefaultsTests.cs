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

    /// <summary>
    /// A section that is itself a map, as the products are, keeps the entries the file holds with their lists, and each
    /// gains every key it was missing.
    /// </summary>
    [Test]
    public void ASectionThatIsAMap_KeepsItsEntries_AndTheirLists()
    {
        BoundSection[] map = [new("Things", typeof(Dictionary<string, ThingOptions>))];
        var kept = JsonNode.Parse("""{ "Things": { "one": { "Names": [ "a", "b" ] } } }""") as JsonObject;

        var one = JsonNode.Parse(AppSettingsDefaults.Render(map, kept))!["Things"]!["one"];

        Assert.That(one?.ToJsonString(), Is.EqualTo("""{"Names":["a","b"],"Count":1}"""));
    }

    /// <summary>A settings type a map holds, with a list and a number.</summary>
    private sealed class ThingOptions
    {
        public IReadOnlyList<string> Names { get; set; } = [];

        public int Count { get; set; } = 1;
    }

    /// <summary>
    /// Two settings types bound to one section stop the file being written, naming the section and both types, so
    /// neither is left out of the file without a word.
    /// </summary>
    [Test]
    public void TwoTypesOnOneSection_Fail_NamingTheSectionAndBoth()
    {
        BoundSection[] shared = [new("Shared", typeof(OneOptions)), new("Shared", typeof(OtherOptions))];

        Assert.That(() => AppSettingsDefaults.Render(shared), Throws.InvalidOperationException
            .With.Message.Contains("Shared").And.Message.Contains(nameof(OneOptions))
            .And.Message.Contains(nameof(OtherOptions)));
    }

    /// <summary>One type bound to its section twice is written once, as bound once.</summary>
    [Test]
    public void OneTypeBoundTwice_IsWrittenOnce()
    {
        var once = new BoundSection("Shared", typeof(OneOptions));

        Assert.That(AppSettingsDefaults.Render([once, once]), Is.EqualTo(AppSettingsDefaults.Render([once])));
    }

    /// <summary>A number a host may leave empty is written as the number it is by default, as any other is.</summary>
    [Test]
    public void ANumberThatMayBeLeftEmpty_IsWrittenAsItsDefault()
    {
        var section = new BoundSection("Shared", typeof(OptionalNumberOptions));

        Assert.That(AppSettingsDefaults.Render([section]), Does.Contain("\"Most\": 10"));
    }

    /// <summary>A settings type with a number that may be left empty.</summary>
    private sealed class OptionalNumberOptions
    {
        public int? Most { get; set; } = 10;
    }

    /// <summary>A settings type with one setting.</summary>
    private sealed class OneOptions
    {
        public int Count { get; set; } = 1;
    }

    /// <summary>A file's profiles with a blank or missing alias are named, and one with an alias is not.</summary>
    [Test]
    public void ProfilesWithoutAnAlias_NamesTheOnesThatLackOne()
    {
        string file = """
                      { "Llm": { "Profiles": {
                        "anthropic": { "Alias": "haiku" },
                        "ollama": { "Alias": "" },
                        "local": { "Model": "m" } } } }
                      """;

        Assert.That(AppSettingsDefaults.ProfilesWithoutAnAlias(file), Is.EqualTo(new[] { "ollama", "local" }));
    }

    /// <summary>Another settings type, with a setting of its own.</summary>
    private sealed class OtherOptions
    {
        public string Name { get; set; } = "other";
    }
}
