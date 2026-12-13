using System.Text.Json;
using LouisAgent.Abstractions.Messages;
using LouisAgent.Api.Contracts;
using LouisAgent.Api.Endpoints;
using LouisAgent.Api.Evals.Config;
using LouisAgent.Api.Evals.Messages;
using LouisAgent.Api.Evals.Messages.Holes;
using LouisAgent.Api.Evals.Messages.Holes.Runs;
using LouisAgent.Api.Evals.Runs;
using LouisAgent.Choices;
using LouisAgent.Core.Config.Models;
using LouisAgent.Evals.Contracts.Api;
using LouisAgent.Evals.Contracts.Runs;
using LouisAgent.Evals.Contracts.Runs.Json;
using LouisAgent.Evals.Contracts.Runs.Models;
using LouisAgent.Evals.Files;
using LouisAgent.Evals.Runs.Store;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using FoundRun = Microsoft.AspNetCore.Http.HttpResults.Results<
    Microsoft.AspNetCore.Http.HttpResults.JsonHttpResult<LouisAgent.Evals.Contracts.Runs.EvalRun>,
    Microsoft.AspNetCore.Http.HttpResults.JsonHttpResult<LouisAgent.Api.Contracts.ApiError>>;
using FoundRuns = Microsoft.AspNetCore.Http.HttpResults.Results<
    Microsoft.AspNetCore.Http.HttpResults.JsonHttpResult<System.Collections.Generic.IReadOnlyList<
        LouisAgent.Evals.Contracts.Api.RunRow>>,
    Microsoft.AspNetCore.Http.HttpResults.JsonHttpResult<LouisAgent.Api.Contracts.ApiError>>;
using StopAnswer = Microsoft.AspNetCore.Http.HttpResults.Results<
    Microsoft.AspNetCore.Http.HttpResults.NoContent,
    Microsoft.AspNetCore.Http.HttpResults.JsonHttpResult<LouisAgent.Api.Contracts.ApiError>>;
using StartAnswer = Microsoft.AspNetCore.Http.HttpResults.Results<
    Microsoft.AspNetCore.Http.HttpResults.Accepted,
    Microsoft.AspNetCore.Http.HttpResults.JsonHttpResult<LouisAgent.Api.Contracts.ApiError>>;

namespace LouisAgent.Api.Evals;

/// <summary>
/// The eval routes' answers: the host's evals, a run started, a run read at its own address, a run stopped or
/// re-graded, and an eval's runs. A start is refused with its reason before anything runs. What is sent is what is
/// kept, in the run's own JSON.
/// </summary>
/// <remarks>
/// Named handlers returning typed results, their checks first as guard clauses (ADR 0051). A start answers 202 with
/// the run's address, Microsoft's Asynchronous Request-Reply, except that the address keeps answering the run once
/// it has ended, since running and ended are the same record.
/// </remarks>
/// <param name="catalog">The host's evals.</param>
/// <param name="desk">The one run going.</param>
/// <param name="work">How a run is played and kept, or none on a host with no data folder.</param>
/// <param name="keepsRecordings">Whether the host keeps recordings, which every live run makes.</param>
/// <param name="clock">The time a run starts at.</param>
/// <seealso href="https://learn.microsoft.com/azure/architecture/patterns/async-request-reply">Asynchronous Request-Reply pattern</seealso>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0051-flat-conditionals-and-named-endpoints.md">ADR 0051: flat conditionals and named endpoints</seealso>
public sealed class EvalHandlers(
    EvalCatalog catalog,
    RunDesk desk,
    RunWork? work,
    bool keepsRecordings,
    TimeProvider clock)
{
    /// <summary>Where a run is read, by its id.</summary>
    public const string RunAddress = "/v1/admin/evals/runs/";

    /// <summary>How a run is played and kept, which a conversation's routes change a kept run through.</summary>
    public RunWork? Work => work;

    /// <summary>Every eval this host has, with its last run in short.</summary>
    public JsonHttpResult<EvalsReply> List()
    {
        var rows = catalog.Names.Select(name => Row(name, catalog.Find(name)!)).ToList();
        return TypedResults.Json(new EvalsReply(rows), RunJson.Options);
    }

    /// <summary>Starts a run of the eval, once every reason to refuse it has been asked.</summary>
    public async Task<StartAnswer> StartAsync(string name, HttpRequest body)
    {
        if (catalog.Find(name) is not { } file) return Unknown(name);
        if (await RequestOf(body) is not { } request)
            return ApiErrors.BadRequest(MessageText.Format(EvalsApiMessage.StartNotRead));
        if (request.Repeats is not (1 or 3))
        {
            var repeats = new RepeatsNotOneOrThreeHoles(request.Repeats);
            return ApiErrors.BadRequest(MessageText.Format(EvalsApiMessage.RepeatsNotOneOrThree, repeats));
        }

        if (!RunPairing.TryReadPair(request, out var pair, out string? unreadable))
            return ApiErrors.BadRequest(unreadable!);

        if (work is null)
        {
            var setting = new NowhereToKeepHoles(EvalsOptions.DataFolderSetting);
            return ApiErrors.BadRequest(MessageText.Format(EvalsApiMessage.NowhereToKeep, setting));
        }

        if (request.Kind == RunKind.Live && !keepsRecordings)
            return ApiErrors.BadRequest(MessageText.Format(EvalsApiMessage.LiveNeedsRecordings));

        var replayed = request.Kind == RunKind.Replay ? LastLiveRun(work.Store, name, pair) : null;
        if (request.Kind == RunKind.Replay && replayed is null)
            return ApiErrors.BadRequest(pair is null
                ? MessageText.Format(EvalsApiMessage.NoLiveRunToReplay)
                : RunPairing.NoLiveRunOn(pair));
        if (replayed is not null && RunPairing.RefuseMoved(replayed, work.Models) is { } moved)
            return ApiErrors.BadRequest(moved);

        // A replay answers on the model its run recorded; a live run on the model its pair resolves to, which the
        // host must have.
        var agentModel = replayed?.AgentModel ?? work.Models.ResolveAgent(pair);
        if (agentModel is null) return ApiErrors.BadRequest(RunPairing.NotHere(pair!, work.Models.Pairs));

        var started = Started(name, file, request, pair, replayed, agentModel, work);
        if (!desk.TryStart(started, work.For(started, file, replayed)))
        {
            var going = new RunGoingHoles(desk.Current?.Id ?? "");
            return ApiErrors.Conflict(MessageText.Format(EvalsApiMessage.RunGoing, going));
        }

        // The address is the answer: the run is read there in its own JSON, as it goes and once it has ended.
        return TypedResults.Accepted(RunAddress + started.Id);
    }

    /// <summary>The run with this id, as it is kept, running or ended.</summary>
    public FoundRun Find(string id)
    {
        if (!RunId.TryParse(id, out _)) return NoSuchRun(id);
        // Kept, or the run going here before its first save.
        if (desk.ReadRunOrGoing(id, () => work?.Store.Find(id)) is not { } run) return NoSuchRun(id);

        return TypedResults.Json(run, RunJson.Options);
    }

    /// <summary>
    /// <c>DELETE /v1/admin/evals/runs/{id}</c>: stops the run going here, which then keeps itself as stopped. A run
    /// this host doesn't have is 404, and one that isn't going 409, with the reason.
    /// </summary>
    public StopAnswer Stop(string id)
    {
        if (!RunId.TryParse(id, out _)) return NoSuchRun(id);
        if (desk.ReadRunOrGoing(id, () => work?.Store.Find(id)) is null) return NoSuchRun(id);
        if (desk.TryStop(id)) return TypedResults.NoContent();

        var notGoing = new RunNotGoingHoles(id);
        return ApiErrors.Conflict(MessageText.Format(EvalsApiMessage.RunNotGoing, notGoing));
    }

    /// <summary>
    /// <c>POST /v1/admin/evals/runs/{id}/regrade</c>: grades the kept run's answers again against its eval file as it
    /// is now, as a run of its own that names the run it re-graded and the live run behind it. It starts at once, with
    /// no ask: the run shows what it did once it has.
    /// </summary>
    public StartAnswer Regrade(string id)
    {
        if (work is null)
        {
            var setting = new NowhereToKeepHoles(EvalsOptions.DataFolderSetting);
            return ApiErrors.BadRequest(MessageText.Format(EvalsApiMessage.NowhereToKeep, setting));
        }

        if (!RunId.TryParse(id, out _) || desk.ReadRun(() => work.Store.Find(id)) is not { } graded)
            return NoSuchRun(id);
        if (catalog.Find(graded.Eval) is not { } file) return Unknown(graded.Eval);

        var at = work.Store.NextId(graded.Eval, clock.GetUtcNow());
        // No agent is asked, so the answers are still the graded run's model's; the marks are this host's judge's.
        var started = new EvalRun(at.Text, graded.Eval, file.Agent.ToString(), graded.AgentModel, work.Models.Judge,
            RunKind.Regrade, graded.Repeats, at.StartedAt, [])
        {
            // The pair the answers were played on goes with them, so a regrade needs none of the host's profiles.
            AskedModel = graded.AskedModel,
            AskedEffort = graded.AskedEffort,
            RegradeOf = graded.Id,
            // The live run whose answers these are: a re-grade of a re-grade or of a replay names the same one.
            ReplayOf = graded.ReplayOf ?? graded.Id
        };
        if (!desk.TryStart(started, work.ForRegrade(started, graded, file)))
        {
            var going = new RunGoingHoles(desk.Current?.Id ?? "");
            return ApiErrors.Conflict(MessageText.Format(EvalsApiMessage.RunGoing, going));
        }

        return TypedResults.Accepted(RunAddress + started.Id);
    }

    /// <summary>The eval's runs in short, the newest first.</summary>
    public FoundRuns RunsOf(string name)
    {
        if (catalog.Find(name) is null) return Unknown(name);

        IReadOnlyList<RunRow> rows = RunsIn(name).Select(RunRow.Of).ToList();
        return TypedResults.Json(rows, RunJson.Options);
    }

    /// <summary>The start's body, read with the run's own options so its kind is read by its wire name.</summary>
    private static async Task<StartRunRequest?> RequestOf(HttpRequest body)
    {
        try
        {
            return await body.ReadFromJsonAsync<StartRunRequest>(RunJson.Options);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    /// <summary>
    /// An eval's row, with its newest run, the run that one is compared with, and its newest live run that finished,
    /// all from the runs read once.
    /// </summary>
    private EvalRow Row(string name, EvalFile file)
    {
        var rows = RunsIn(name).Select(RunRow.Of).ToList();
        var last = rows.FirstOrDefault();
        var lastLive = rows.FirstOrDefault(row => row is { Kind: RunKind.Live, Status: RunStatus.Finished });
        return new EvalRow(name, file.Agent.ToString(), file.Conversations.Count, last, lastLive)
        {
            RunBefore = last is null ? null : new RunHistory(rows).FindBefore(last)
        };
    }

    /// <summary>The eval's runs as they really are, the newest first; none without a data folder.</summary>
    private IEnumerable<EvalRun> RunsIn(string name) => desk.ReadRuns(() => work?.Store.Of(name) ?? []);

    /// <summary>
    /// The run as it starts, on the models it is measured on: its id the store's next for the eval, from the time to
    /// the second.
    /// </summary>
    private EvalRun Started(string name, EvalFile file, StartRunRequest request, ModelPair? pair, EvalRun? replayed,
        ResolvedModel agentModel, RunWork run)
    {
        var at = run.Store.NextId(name, clock.GetUtcNow());
        // A replay plays the live run's repeats back, as many as it recorded, with its answers and its judge's marks,
        // so it was measured on that run's models and asked on that run's pair, not the host's.
        int repeats = replayed?.Repeats ?? request.Repeats;
        var judgeModel = replayed is null ? run.Models.Judge : replayed.JudgeModel;
        return new EvalRun(at.Text, name, file.Agent.ToString(), agentModel, judgeModel, request.Kind, repeats,
            at.StartedAt, [])
        {
            ReplayOf = replayed?.Id,
            AskedModel = replayed is null ? pair?.Model : replayed.AskedModel,
            AskedEffort = replayed is null ? pair?.Effort.Wire() : replayed.AskedEffort
        };
    }

    /// <summary>
    /// The eval's newest live run that finished, on this pair when one is named, the one a replay plays back, or none.
    /// </summary>
    private EvalRun? LastLiveRun(RunStore store, string name, ModelPair? pair) => desk.ReadRuns(() => store.Of(name))
        .FirstOrDefault(run => run is { Kind: RunKind.Live, Status: RunStatus.Finished } &&
                               (pair is null || RunPairing.IsOn(run, pair)));

    /// <summary>The refusal of an eval this host doesn't have.</summary>
    private static JsonHttpResult<ApiError> Unknown(string name)
    {
        var unknown = new UnknownEvalHoles(name);
        return ApiErrors.NotFound(MessageText.Format(EvalsApiMessage.UnknownEval, unknown));
    }

    /// <summary>The answer for an id that names no run, which a conversation's routes give too.</summary>
    internal static JsonHttpResult<ApiError> NoSuchRun(string id)
    {
        var none = new NoSuchRunHoles(id);
        return ApiErrors.NotFound(MessageText.Format(EvalsApiMessage.NoSuchRun, none));
    }
}
