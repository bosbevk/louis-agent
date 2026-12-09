using LouisAgent.Core.Config;
using LouisAgent.Core.Hosting.Prompts;
using LouisAgent.Core.Prompting;
using LouisAgent.Core.Prompting.Headers.Variants;

namespace LouisAgent.Core.Tests.Hosting.Prompts;

/// <summary>
/// A model with files of its own beside a voice or a skill reads those, and a skill one of them leaves out is neither
/// in its prompt nor readable; every other model reads exactly what it read before.
/// </summary>
public class SkillLoaderVariantTests
{
    private const string Mode = "testprod/voice-en";

    private static readonly AgentOptions Options = new()
    {
        SkillsDirectory = TestPaths.Skills,
        DefaultVoice = Mode
    };

    /// <summary>The prompt a session of the test product's mode gets on this model.</summary>
    private static string PromptOf(string? model) =>
        SkillLoader.Load(Options, TestTools.Catalog.Toolsets, Mode, RoleLevel.Agent, null, PromptVariant.For(model))
            .Documentation;

    /// <summary>A model no file is named for gets the prompt it had before, to the byte.</summary>
    [TestCase("claude-haiku-5-5")]
    [TestCase(null)]
    public void AModelNoFileNames_GetsThePromptAsBefore(string? model)
    {
        string before = SkillLoader.Load(Options, TestTools.Catalog.Toolsets, Mode).Documentation;

        Assert.That(PromptOf(model), Is.EqualTo(before));
    }

    /// <summary>
    /// The model's own voice and skill replace the base ones, and the one it leaves out is not listed.
    /// </summary>
    [Test]
    public void AModelsOwnFiles_ReplaceTheBase_AndALeftOutSkillIsNotListed()
    {
        string prompt = PromptOf("tiny:1b");

        Assert.That(prompt, Does.Contain("Keep it short.").And.Contain("Two sentences."));
        Assert.That(prompt, Does.Not.Contain("You are **Testprod**, a test product.")
            .And.Not.Contain("three short sentences"));
        Assert.That(prompt, Does.Not.Contain("testprod/price-list"));
    }

    /// <summary>
    /// A family's file reaches every size of it, while a size's own file stays that size's: the base house rules for
    /// the plain family, its short voice, and no price list.
    /// </summary>
    [Test]
    public void AFamilysFile_ReachesTheFamily_AndASizesFile_OnlyThatSize()
    {
        var skills = SkillLoader.SkillsOf(Options, Mode, RoleLevel.Agent, PromptVariant.For("tiny"));

        Assert.That(skills.Select(s => s.Name), Is.EqualTo(new[] { "testprod/house-rules" }));
        Assert.That(skills[0].Body, Does.Contain("three short sentences"));
        Assert.That(PromptOf("tiny"), Does.Contain("Keep it short."));
    }
}
