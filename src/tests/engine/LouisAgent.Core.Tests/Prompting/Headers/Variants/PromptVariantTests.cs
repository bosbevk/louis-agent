using LouisAgent.Core.Prompting;
using LouisAgent.Core.Prompting.Headers;
using LouisAgent.Core.Prompting.Headers.Variants;
using LouisAgent.Core.Prompting.Roles;

namespace LouisAgent.Core.Tests.Prompting.Headers.Variants;

/// <summary>
/// A prompt file may have a file per model beside it, found by the model's exact name, then its family, then the base
/// file; a model no variant names reads the base, so its prompt never changes.
/// </summary>
public class PromptVariantTests
{
    private const string Voice = "agents/testprod/voice-en.md";
    private const string HouseRules = "agents/testprod/skills/house-rules/SKILL.md";

    /// <summary>A model's name gives a key a file name can hold, and its family is the part before the tag.</summary>
    [TestCase("qwen3.5:4b", "qwen3.5-4b", "qwen3.5")]
    [TestCase("qwen3:4b-instruct-2507-q4_K_M", "qwen3-4b-instruct-2507-q4_k_m", "qwen3")]
    [TestCase("hf.co/someone/Repo:Q4", "repo-q4", "repo")]
    [TestCase("claude-haiku-5-5", "claude-haiku-5-5", "claude-haiku-5-5")]
    public void AModelsName_GivesItsExactAndFamilyKeys(string model, string exact, string family)
    {
        var variant = PromptVariant.For(model);

        Assert.That((variant?.Exact, variant?.Family), Is.EqualTo((exact, family)));
    }

    /// <summary>
    /// A file is named for a model's name as a file name holds it, not for the model itself: two names that differ only
    /// where a file name can't, a tag's colon against a dash, read the same files.
    /// </summary>
    [TestCase("qwen3.5:4b", "qwen3.5-4b")]
    [TestCase("Qwen3.5:4B", "qwen3.5--4b")]
    public void NamesAFileNameCantTellApart_ShareTheirFiles(string model, string sameFiles) =>
        Assert.That(PromptVariant.For(model)!.Exact, Is.EqualTo(PromptVariant.For(sameFiles)!.Exact));

    /// <summary>With no model named there is nothing to look for.</summary>
    [TestCase(null)]
    [TestCase("")]
    public void NoModel_HasNoVariant(string? model) => Assert.That(PromptVariant.For(model), Is.Null);

    /// <summary>The exact model's file comes first, then the family's, then the base.</summary>
    [Test]
    public void AFile_IsFoundExact_ThenFamily_ThenTheBase()
    {
        var tiny1b = PromptVariant.For("tiny:1b")!;
        var tiny = PromptVariant.For("tiny")!;

        Assert.That(tiny1b.PathOf(HouseRules), Is.EqualTo("agents/testprod/skills/house-rules/SKILL.tiny-1b.md"));
        Assert.That(tiny1b.PathOf(Voice), Is.EqualTo("agents/testprod/voice-en.tiny.md"));
        Assert.That(tiny.PathOf(Voice), Is.EqualTo("agents/testprod/voice-en.tiny.md"));
        Assert.That(tiny.PathOf(HouseRules), Is.EqualTo(HouseRules));
    }

    /// <summary>A family is matched whole: a longer name that starts the same is another model.</summary>
    [Test]
    public void AFamily_NeverMatchesALongerName()
    {
        var tinier = PromptVariant.For("tinier:1b")!;

        Assert.That((tinier.PathOf(Voice), tinier.PathOf(HouseRules)), Is.EqualTo((Voice, HouseRules)));
    }

    /// <summary>A variant's header names its base, as the base's own does.</summary>
    [Test]
    public void AVariantsHeader_NamesItsBase()
    {
        var voice = PromptCatalog.Get("agents/testprod/voice-en.tiny.md")?.Header?.Name;
        var skill = PromptCatalog.Get("agents/testprod/skills/house-rules/SKILL.tiny-1b.md")?.Header?.Name;

        Assert.That((voice, skill), Is.EqualTo(("voice-en", "house-rules")));
    }

    /// <summary>A variant is a voice's other words, never a mode a session can name.</summary>
    [Test]
    public void AVariant_IsNoMode()
    {
        Assert.That(RoleCatalog.Available(RoleLevel.Agent), Does.Contain("testprod/voice-en"));
        Assert.That(RoleCatalog.Available(RoleLevel.Agent), Has.None.Contains("tiny"));
    }
}
