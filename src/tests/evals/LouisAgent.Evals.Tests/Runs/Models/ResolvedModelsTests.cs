using LouisAgent.Core.Config;
using LouisAgent.Core.Config.Choices;
using LouisAgent.Evals.Contracts.Runs.Models;
using LouisAgent.Evals.Runs;

namespace LouisAgent.Evals.Tests.Runs.Models;

/// <summary>A run records the model its settings resolve to: the model's own id, and the thinking it uses.</summary>
[TestFixture]
public sealed class ResolvedModelsTests
{
    /// <summary>The effort named is recorded by its wire name, beside the provider and the model's id.</summary>
    [Test]
    public void ANamedEffort_IsRecorded()
    {
        var llm = new LlmOptions
        {
            Provider = "anthropic",
            Model = "claude-sonnet-5-5",
            Thinking = ThinkingEffort.High
        };

        var onSonnet = new ResolvedModel("anthropic", "claude-sonnet-5-5", "high");
        Assert.That(ResolvedModels.From(llm), Is.EqualTo(onSonnet));
    }

    /// <summary>With none named, Anthropic reasons at medium and a local model not at all, as the run says.</summary>
    [TestCase("anthropic", "medium")]
    [TestCase("ollama", ResolvedModel.NoThinking)]
    public void NoEffortNamed_RecordsTheOneItRunsAt(string provider, string thinking)
    {
        var llm = new LlmOptions
        {
            Provider = provider,
            Model = "a-model"
        };

        Assert.That(ResolvedModels.From(llm).Thinking, Is.EqualTo(thinking));
    }
}
