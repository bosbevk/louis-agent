namespace LouisAgent.Evals.Contracts.Runs.Models;

/// <summary>
/// The model a run's agent answered on, or its judge marked with, as the host resolved it: the provider, the model's
/// own id and how hard it reasoned, never the name of the profile that chose them.
/// </summary>
/// <remarks>
/// The three only mean something together, so they are one value (Extract Class, for a data clump) that a run holds
/// twice, once for the agent and once for the judge.
/// </remarks>
/// <param name="Provider">The provider the model ran on, as the host's settings name it.</param>
/// <param name="Model">The model's own id, as the provider pins it.</param>
/// <param name="Thinking">How hard it reasoned, by its wire name, or <see cref="NoThinking"/>.</param>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0134-an-eval-is-one-file-of-conversations.md">ADR 0134: an eval is one file of conversations</seealso>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0123-ask-the-type.md">ADR 0123: ask the type</seealso>
public sealed record ResolvedModel(string Provider, string Model, string Thinking)
{
    /// <summary>What a model that doesn't reason says for its thinking.</summary>
    public const string NoThinking = "off";
}
