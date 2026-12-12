using LouisAgent.Core.Prompting.Headers;
using LouisAgent.Core.Prompting.Headers.Variants;

namespace LouisAgent.Core.Tests.Prompting.Headers.Variants;

/// <summary>
/// A model's file beside a prompt is checked when the host reads every prompt, so one no model would read, or one
/// that would change what every model gets, stops the host with its reason instead of being quietly ignored.
/// </summary>
public class PromptVariantCheckTests
{
    private const string Always = "  level: agent\n  load: always\n";
    private const string LeftOut = "  level: agent\n  load: left-out\n";

    /// <summary>A prompt file as the host reads it, with this name and metadata in its header.</summary>
    private static PromptFile Prompt(string path, string name, string metadata = "  level: agent\n") =>
        PromptHeaders.Split(path, $"---\nname: {name}\ndescription: A prompt.\nmetadata:\n{metadata}---\n# Body\n");

    /// <summary>What the check says of these files.</summary>
    private static string? ProblemOf(params PromptFile[] files) =>
        PromptVariantCheck.Problem(files.ToDictionary(file => file.Path, StringComparer.Ordinal));

    /// <summary>A voice and a skill with their model's files, one leaving the skill out, pass.</summary>
    [Test]
    public void ModelsFilesThatKeepTheRules_Pass()
    {
        string? problem = ProblemOf(
            Prompt("agents/a/voice.md", "voice"), Prompt("agents/a/voice.tiny.md", "voice"),
            Prompt("agents/a/skills/x/SKILL.md", "x", Always), Prompt("agents/a/skills/x/SKILL.tiny.md", "x", LeftOut));

        Assert.That(problem, Is.Null);
    }

    /// <summary>A model's file with no base beside it is read by no model.</summary>
    [Test]
    public void AModelsFileWithoutItsBase_IsRefused() =>
        Assert.That(ProblemOf(Prompt("agents/a/voice.tiny.md", "voice")),
            Does.Contain("agents/a/voice.tiny.md").And.Contain("there is no agents/a/voice.md"));

    /// <summary>
    /// The principles and the toolset guides are read alike by every model, so a model's file there is refused.
    /// </summary>
    [Test]
    public void AModelsFileOutsideAnIdentity_IsRefused() =>
        Assert.That(ProblemOf(Prompt("shared/principles.md", "principles"),
                Prompt("shared/principles.tiny.md", "principles")),
            Does.Contain("shared/principles.tiny.md").And.Contain("only an identity's voice or skill"));

    /// <summary>A skill's own file saying left-out would drop it for every model, so only a model's file may.</summary>
    [Test]
    public void LeftOutInASkillsOwnFile_IsRefused() =>
        Assert.That(ProblemOf(Prompt("agents/a/skills/x/SKILL.md", "x", LeftOut)),
            Does.Contain("agents/a/skills/x/SKILL.md").And.Contain("left-out belongs in a model's own file"));

    /// <summary>A voice is never left out, whatever model reads it.</summary>
    [Test]
    public void LeftOutInAModelsVoice_IsRefused() =>
        Assert.That(ProblemOf(Prompt("agents/a/voice.md", "voice"),
                Prompt("agents/a/voice.tiny.md", "voice", LeftOut)),
            Does.Contain("agents/a/voice.tiny.md").And.Contain("left-out belongs in a model's own file"));

    /// <summary>A session opens with its base voice's toolsets, so a model's voice must name the same ones.</summary>
    [Test]
    public void AModelsVoiceWithOtherToolsets_IsRefused() =>
        Assert.That(ProblemOf(Prompt("agents/a/voice.md", "voice", "  level: agent\n  toolsets: web\n"),
                Prompt("agents/a/voice.tiny.md", "voice", "  level: agent\n  toolsets: web, files\n")),
            Does.Contain("agents/a/voice.tiny.md").And.Contain("the toolsets its base agents/a/voice.md names"));

    /// <summary>
    /// An ask runs the agent on the pair its base voice names, so a model's voice names the same pair, or none when
    /// its base names none; one beside a base on that pair passes.
    /// </summary>
    [TestCase("  level: agent\n  model: qwen\n  effort: off\n", "  level: agent\n  model: haiku\n  effort: low\n")]
    [TestCase("  level: agent\n  model: haiku\n  effort: low\n", "  level: agent\n")]
    [TestCase("  level: agent\n", "  level: agent\n  model: haiku\n  effort: low\n")]
    public void AModelsVoiceOnAnotherPair_IsRefused(string baseMetadata, string variantMetadata)
    {
        const string samePair = "  level: agent\n  model: haiku\n  effort: low\n";
        var onTheSame = ProblemOf(Prompt("agents/a/voice.md", "voice", samePair),
            Prompt("agents/a/voice.tiny.md", "voice", samePair));

        string? problem = ProblemOf(Prompt("agents/a/voice.md", "voice", baseMetadata),
            Prompt("agents/a/voice.tiny.md", "voice", variantMetadata));

        Assert.Multiple(() =>
        {
            Assert.That(problem, Does.StartWith("agents/a/voice.tiny.md")
                .And.Contain("the model and effort its base agents/a/voice.md names"));
            Assert.That(onTheSame, Is.Null);
        });
    }

    /// <summary>
    /// A model's file stands in for its base at the base's level, so a mode's can't say it is a subagent.
    /// </summary>
    [Test]
    public void AModelsVoiceAtAnotherLevel_IsRefused() =>
        Assert.That(ProblemOf(Prompt("agents/a/voice.md", "voice"),
                Prompt("agents/a/voice.tiny.md", "voice", "  level: subagent\n")),
            Does.Contain("agents/a/voice.tiny.md").And.Contain("the level its base agents/a/voice.md names"));
}
