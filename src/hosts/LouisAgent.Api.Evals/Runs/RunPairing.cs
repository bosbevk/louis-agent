using LouisAgent.Abstractions.Messages;
using LouisAgent.Api.Evals.Messages;
using LouisAgent.Api.Evals.Messages.Holes.Pairs;
using LouisAgent.Choices;
using LouisAgent.Core.Config.Models;
using LouisAgent.Evals.Contracts.Api;
using LouisAgent.Evals.Contracts.Runs;
using LouisAgent.Evals.Contracts.Runs.Models;

namespace LouisAgent.Api.Evals.Runs;

/// <summary>
/// What a start asks about the model and effort a run plays on: whether the request names a pair we can read, whether
/// the host has it, which kept run was played on it, and whether it still answers on the model that run recorded. Each
/// check answers the refusal's words, or none.
/// </summary>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0134-an-eval-is-one-file-of-conversations.md">ADR 0134: an eval is one file of conversations</seealso>
internal static class RunPairing
{
    /// <summary>What a refusal names for a model the host no longer has.</summary>
    private const string NoModel = "no model";

    /// <summary>What a refusal names for the pair of a run that named none, on a host that offers no pairs.</summary>
    private const string HostsOwn = "the host's own model";

    /// <summary>
    /// The pair the start names, none when it names neither word; half a pair or an effort that isn't one is refused,
    /// naming the effort words.
    /// </summary>
    public static bool TryReadPair(StartRunRequest request, out ModelPair? pair, out string? refusal)
    {
        pair = null;
        refusal = null;
        if (string.IsNullOrWhiteSpace(request.Model) && string.IsNullOrWhiteSpace(request.Effort)) return true;
        if (ModelPair.TryParse(request.Model, request.Effort, out pair)) return true;

        var unreadable = new PairUnreadableHoles(ModelPair.Efforts);
        refusal = MessageText.Format(EvalsApiMessage.PairUnreadable, unreadable);
        return false;
    }

    /// <summary>The refusal of a live run on a pair the host doesn't have, listing the pairs it does.</summary>
    public static string NotHere(ModelPair pair, ModelPairs pairs)
    {
        var notHere = new PairNotHereHoles(pair.Text, pairs.Text);
        return MessageText.Format(EvalsApiMessage.PairNotHere, notHere);
    }

    /// <summary>The refusal of a replay on a pair no finished live run was played on.</summary>
    public static string NoLiveRunOn(ModelPair pair)
    {
        var noRun = new NoLiveRunOnPairHoles(pair.Text);
        return MessageText.Format(EvalsApiMessage.NoLiveRunOnPair, noRun);
    }

    /// <summary>Whether a kept run was asked for this pair.</summary>
    public static bool IsOn(EvalRun run, ModelPair pair) =>
        run.AskedModel == pair.Model && run.AskedEffort == pair.Effort.Wire();

    /// <summary>
    /// The refusal of a replay of a run whose pair no longer answers on the model the run recorded, naming the pair
    /// and both models; a run that named no pair is held to the host's own model, which it ran on. A run that recorded
    /// words which don't read as a pair is refused, naming them.
    /// </summary>
    public static string? RefuseMoved(EvalRun replayed, RunModels models)
    {
        bool namedAWord = !string.IsNullOrWhiteSpace(replayed.AskedModel) ||
                          !string.IsNullOrWhiteSpace(replayed.AskedEffort);
        if (!ModelPair.TryParse(replayed.AskedModel, replayed.AskedEffort, out var pair) && namedAWord)
        {
            var words = ModelPair.Say(replayed.AskedModel, replayed.AskedEffort);
            var unreadable = new ReplayPairUnreadableHoles(replayed.Id, words, ModelPair.Efforts);
            return MessageText.Format(EvalsApiMessage.ReplayPairUnreadable, unreadable);
        }

        var now = models.ResolveAgent(pair);
        if (now == replayed.AgentModel) return null;

        string named = pair?.Text ?? models.Pairs.Default?.Text ?? HostsOwn;
        var moved = new ReplayModelMovedHoles(named, Say(replayed.AgentModel), now is null ? NoModel : Say(now));
        return MessageText.Format(EvalsApiMessage.ReplayModelMoved, moved);
    }

    /// <summary>A model as a person would name it: its id, then where it ran and how hard it thought.</summary>
    private static string Say(ResolvedModel model) => $"{model.Model} ({model.Provider}, thinking {model.Thinking})";
}
