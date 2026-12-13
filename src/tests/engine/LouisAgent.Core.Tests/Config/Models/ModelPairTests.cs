using LouisAgent.Core.Config;
using LouisAgent.Core.Config.Choices;
using LouisAgent.Core.Config.Models;

namespace LouisAgent.Core.Tests.Config.Models;

/// <summary>
/// A model word and an effort word, such as <c>haiku at low</c>: how one reads, and what a profile's is.
/// </summary>
public class ModelPairTests
{
    /// <summary>A pair reads as its two words with <c>at</c> between them.</summary>
    [Test]
    public void Text_NamesTheModelAtTheEffort() =>
        Assert.That(new ModelPair("haiku", ThinkingEffort.Low).Text, Is.EqualTo("haiku at low"));

    /// <summary>Any two words are said as a pair would be, as they were given, whether or not they read as one.</summary>
    [TestCase("haiku", "hihg", "haiku at hihg")]
    [TestCase("Haiku", null, "Haiku at ")]
    [TestCase(null, "low", " at low")]
    public void Say_PutsAnyTwoWordsAsAPairWould(string? model, string? effort, string expected) =>
        Assert.That(ModelPair.Say(model, effort), Is.EqualTo(expected));

    /// <summary>Two words that are both given and read make a pair, the case of each ignored.</summary>
    [TestCase("haiku", "low", "haiku at low")]
    [TestCase("sonnet", "HIGH", "sonnet at high")]
    [TestCase(" qwen ", "off", "qwen at off")]
    [TestCase("Haiku", "LOW", "haiku at low")]
    public void TryParse_TakesAModelAndAnEffort(string model, string effort, string expected)
    {
        Assert.That(ModelPair.TryParse(model, effort, out var pair), Is.True);
        Assert.That(pair!.Text, Is.EqualTo(expected));
    }

    /// <summary>Half a pair, a blank word or an effort that isn't one is no pair.</summary>
    [TestCase(null, "low")]
    [TestCase("haiku", null)]
    [TestCase("  ", "low")]
    [TestCase("haiku", "")]
    [TestCase("haiku", "lots")]
    [TestCase("haiku", "1")]
    public void TryParse_RefusesWhatIsNotWholeAndKnown(string? model, string? effort) =>
        Assert.That(ModelPair.TryParse(model, effort, out _), Is.False);

    /// <summary>
    /// A profile's pair is its alias and the effort it resolves to: medium on Anthropic, off elsewhere.
    /// </summary>
    [TestCase("anthropic", null, "haiku at medium")]
    [TestCase("anthropic", ThinkingEffort.Low, "haiku at low")]
    [TestCase("ollama", null, "haiku at off")]
    [TestCase("ollama", ThinkingEffort.High, "haiku at high")]
    public void Of_ReadsTheAliasAndTheResolvedEffort(string provider, ThinkingEffort? thinking, string expected)
    {
        var profile = new LlmOptions
        {
            Provider = provider,
            Alias = "haiku",
            Thinking = thinking
        };

        Assert.That(ModelPair.Of(profile).Text, Is.EqualTo(expected));
    }
}
