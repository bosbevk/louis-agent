using LouisAgent.Core.Config.Models;
using LouisAgent.Evals.Contracts.Runs.Models;

namespace LouisAgent.Api.Evals;

/// <summary>
/// The models this host's runs are played on, as it resolved them at start-up: the agent's, which a live run and a
/// replay record, and the judge's, which every run it grades records. A run may also name a pair, which this
/// resolves to the model of the profile that pair belongs to.
/// </summary>
/// <param name="Agent">The model the host's agent answers on.</param>
/// <param name="Judge">The model the judge marks criteria with.</param>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0134-an-eval-is-one-file-of-conversations.md">ADR 0134: an eval is one file of conversations</seealso>
public sealed record RunModels(ResolvedModel Agent, ResolvedModel Judge)
{
    /// <summary>The pairs the host offers, which a run may name one of.</summary>
    public ModelPairs Pairs { get; init; } = ModelPairs.None;

    /// <summary>The model each of the host's profiles resolves to, by the profile's name.</summary>
    public IReadOnlyDictionary<string, ResolvedModel> Profiles { get; init; } =
        new Dictionary<string, ResolvedModel>();

    /// <summary>
    /// The model a run asked for this pair answers on; the host's own when it asked for none or for its own pair, and
    /// none when the host doesn't have the pair.
    /// </summary>
    public ResolvedModel? ResolveAgent(ModelPair? pair)
    {
        if (Pairs.IsDefault(pair)) return Agent;

        return Pairs.TryResolve(pair, out string? profile) && Profiles.TryGetValue(profile!, out var model)
            ? model
            : null;
    }
}
