using LouisAgent.Choices;
using LouisAgent.Core.Config;
using LouisAgent.Evals.Contracts.Runs.Models;

namespace LouisAgent.Evals.Runs;

/// <summary>
/// The model a run records, read from the same settings its client was built from, so what a run says it ran on is
/// what it ran on.
/// </summary>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0134-an-eval-is-one-file-of-conversations.md">ADR 0134: an eval is one file of conversations</seealso>
public static class ResolvedModels
{
    /// <summary>The provider, the model's id and how hard it reasons, from these settings.</summary>
    public static ResolvedModel From(LlmOptions llm) =>
        new(llm.Provider, llm.Model, llm.ResolveThinking()?.Wire() ?? ResolvedModel.NoThinking);
}
