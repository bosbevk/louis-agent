using System.Net;
using LouisAgent.Api.Testing;
using LouisAgent.Core.Config;
using LouisAgent.Evals.Contracts.Runs;
using LouisAgent.Evals.Contracts.Runs.Models;
using LouisAgent.Evals.Runs;
using LouisAgent.Evals.Runs.Store;
using Microsoft.Extensions.AI;
using static LouisAgent.Api.Evals.Tests.EvalsTestHost;

namespace LouisAgent.Api.Evals.Tests.Pairs;

/// <summary>
/// An eval run may name the model and effort it plays on. A live run records the pair it was asked for beside the
/// model it resolved to and opens every session on it; a replay plays the run it replays on that run's pair; a
/// re-grade keeps the pair of the run it graded.
/// </summary>
public class PairedRunTests
{
    private const string Criterion = "Greets the person";

    /// <summary>The host's profiles: haiku at low is its own, and qwen at off is the other pair it offers.</summary>
    private static readonly LlmSettings Llm = TestModels.HaikuAndQwen();

    private static readonly ResolvedModel OnQwen = ResolvedModels.From(Llm.Profiles["ollama"]);

    /// <summary>
    /// A live run on a pair records the pair and the model it resolved to, and opens its sessions on it.
    /// </summary>
    [Test]
    public async Task ALiveRunOnAPair_RecordsThePairAndItsModel_AndOpensEachSessionOnIt()
    {
        await using var host = await StartAsync(Answering("Hello."), llm: Llm);

        var run = await host.RunToTheEndAsync(model: "qwen", effort: "off");

        Assert.That(run.Status, Is.EqualTo(RunStatus.Finished), run.StoppedBecause);
        Assert.That((run.AskedModel, run.AskedEffort), Is.EqualTo(("qwen", "off")));
        Assert.That(run.AgentModel, Is.EqualTo(OnQwen));
        Assert.That(host.BuiltProfiles, Has.Some.Contain("llm:ollama"));
    }

    /// <summary>A live run that names none records none, runs on the host's own and builds no other engine.</summary>
    [Test]
    public async Task ALiveRunNamingNone_RecordsNone_AndRunsOnTheHostsOwn()
    {
        await using var host = await StartAsync(Answering("Hello."), llm: Llm);

        var run = await host.RunToTheEndAsync();

        Assert.That((run.AskedModel, run.AskedEffort), Is.EqualTo(((string?)null, (string?)null)));
        Assert.That(run.AgentModel, Is.EqualTo(ResolvedModels.From(Llm.HostProfile())));
        Assert.That(host.BuiltProfiles, Has.None.Contain("llm:"));
    }

    /// <summary>Half a pair, or an effort that isn't one, is refused, and the refusal names the effort words.</summary>
    [TestCase("qwen", null)]
    [TestCase(null, "off")]
    [TestCase("qwen", "extreme")]
    public async Task AHalfPair_OrAnUnknownEffort_IsABadRequest_NamingTheEffortWords(string? model, string? effort)
    {
        await using var host = await StartAsync(Answering("Hello."), llm: Llm);

        using var response = await host.StartRunAsync(model: model, effort: effort);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
        Assert.That(await response.Content.ReadAsStringAsync(), Does.Contain("off, low, medium, high"));
    }

    /// <summary>
    /// A live run on a pair the host doesn't have is refused, listing the host's pairs, the default marked.
    /// </summary>
    [Test]
    public async Task ALiveRunOnAPairTheHostLacks_IsABadRequest_ListingTheHostsPairs()
    {
        await using var host = await StartAsync(Answering("Hello."), llm: Llm);

        using var response = await host.StartRunAsync(model: "opus", effort: "high");

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
        Assert.That(await response.Content.ReadAsStringAsync(),
            Does.Contain("opus at high").And.Contain("haiku at low (default), qwen at off"));
    }

    /// <summary>
    /// A replay naming a pair plays the newest finished live run of that pair, not the newest of any.
    /// </summary>
    [Test]
    public async Task AReplayNamingAPair_PlaysTheNewestLiveRunOfThatPair()
    {
        await using var host = await StartAsync(Answering("Hello."), llm: Llm);
        var onQwen = await host.RunToTheEndAsync(model: "qwen", effort: "off");
        await host.RunToTheEndAsync();

        var replay = await host.RunToTheEndAsync(RunKind.Replay, "qwen", "off");

        Assert.That(replay.Status, Is.EqualTo(RunStatus.Finished), replay.StoppedBecause);
        Assert.That(replay.ReplayOf, Is.EqualTo(onQwen.Id));
    }

    /// <summary>
    /// A replay naming a pair in another case plays the newest live run that named that pair, not a newer one that
    /// named none, even though that one ran on the same default.
    /// </summary>
    [Test]
    public async Task AReplayNamingAPairInAnotherCase_PlaysTheNewestLiveRunThatNamedIt()
    {
        await using var host = await StartAsync(Answering("Hello."), llm: Llm);
        var namedIt = await host.RunToTheEndAsync(model: "haiku", effort: "low");
        await host.RunToTheEndAsync();

        var replay = await host.RunToTheEndAsync(RunKind.Replay, "Haiku", "LOW");

        Assert.That(replay.ReplayOf, Is.EqualTo(namedIt.Id));
    }

    /// <summary>A replay naming none plays the newest finished live run of any pair.</summary>
    [Test]
    public async Task AReplayNamingNone_PlaysTheNewestLiveRunOfAnyPair()
    {
        await using var host = await StartAsync(Answering("Hello."), llm: Llm);
        await host.RunToTheEndAsync(model: "qwen", effort: "off");
        var onTheDefault = await host.RunToTheEndAsync();

        var replay = await host.RunToTheEndAsync(RunKind.Replay);

        Assert.That(replay.ReplayOf, Is.EqualTo(onTheDefault.Id));
    }

    /// <summary>
    /// A replay opens every session on the pair the replayed run recorded, whether it named that pair or none, on a
    /// host that has built no engine yet.
    /// </summary>
    [TestCase(null, null)]
    [TestCase("qwen", "off")]
    public async Task AReplay_OpensEverySession_OnTheReplayedRunsPair_NamedOrNot(string? model, string? effort)
    {
        await using var before = await StartAsync(Answering("Hello."), llm: Llm);
        await before.RunToTheEndAsync(model: "qwen", effort: "off");
        await using var after = await StartAsync(Answering("Hello."), sameFoldersAs: before, llm: Llm);

        var replay = await after.RunToTheEndAsync(RunKind.Replay, model, effort);

        Assert.That(replay.Status, Is.EqualTo(RunStatus.Finished), replay.StoppedBecause);
        Assert.That((replay.AskedModel, replay.AskedEffort), Is.EqualTo(("qwen", "off")));
        Assert.That(after.BuiltProfiles, Has.Some.Contain("llm:ollama"));
    }

    /// <summary>A replay naming a pair no finished live run was played on is refused, naming the pair.</summary>
    [Test]
    public async Task AReplayNamingAPairWithNoLiveRun_IsABadRequest_NamingThePair()
    {
        await using var host = await StartAsync(Answering("Hello."), llm: Llm);
        await host.RunToTheEndAsync();

        using var response = await host.StartRunAsync(kind: RunKind.Replay, model: "qwen", effort: "off");

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
        Assert.That(await response.Content.ReadAsStringAsync(), Does.Contain("qwen at off"));
    }

    /// <summary>
    /// A replay of a run whose pair now resolves to another model than the run recorded is refused, naming the pair,
    /// the model it recorded and the model it resolves to now.
    /// </summary>
    [Test]
    public async Task AReplayWhosePairMoved_IsABadRequest_NamingBothModels()
    {
        await using var host = await StartAsync(Answering("Hello."), llm: Llm);
        var live = await host.RunToTheEndAsync(model: "qwen", effort: "off");
        new RunStore(host.RunsFolder).Save(live with { AgentModel = OnQwen with { Model = "qwen-before" } });

        using var response = await host.StartRunAsync(kind: RunKind.Replay);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
        Assert.That(await response.Content.ReadAsStringAsync(),
            Does.Contain("qwen at off").And.Contain("qwen-before").And.Contain(OnQwen.Model));
    }

    /// <summary>
    /// A replay of a run that named no pair, once the host's own model is another than the run recorded, is refused,
    /// naming the host's own pair and both models.
    /// </summary>
    [Test]
    public async Task AReplayOfARunNamingNone_WhoseHostsOwnModelMoved_IsABadRequest_NamingBothModels()
    {
        await using var host = await StartAsync(Answering("Hello."), llm: Llm);
        var live = await host.RunToTheEndAsync();
        var onTheHostsOwn = ResolvedModels.From(Llm.HostProfile());
        new RunStore(host.RunsFolder).Save(live with { AgentModel = onTheHostsOwn with { Model = "haiku-before" } });

        using var response = await host.StartRunAsync(kind: RunKind.Replay);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
        Assert.That(await response.Content.ReadAsStringAsync(),
            Does.Contain("haiku at low").And.Contain("haiku-before").And.Contain(onTheHostsOwn.Model));
    }

    /// <summary>A replay of a run whose pair has left the host is refused too, naming the pair it recorded.</summary>
    [Test]
    public async Task AReplayWhosePairLeftTheHost_IsABadRequest_NamingThePair()
    {
        await using var before = await StartAsync(Answering("Hello."), llm: Llm);
        await before.RunToTheEndAsync(model: "qwen", effort: "off");
        await using var after = await StartAsync(Answering("Hello."), sameFoldersAs: before);

        using var response = await after.StartRunAsync(kind: RunKind.Replay);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
        Assert.That(await response.Content.ReadAsStringAsync(), Does.Contain("qwen at off"));
    }

    /// <summary>
    /// A replay of a run whose recorded pair doesn't read, half a pair or an effort that isn't one, is refused, naming
    /// the run, the words it recorded and the effort words; no run starts and no run file is added.
    /// </summary>
    [TestCase("haiku", null, "haiku at ")]
    [TestCase("haiku", "extreme", "haiku at extreme")]
    public async Task AReplayOfARunWhoseRecordedPairDoesNotRead_IsABadRequest_NamingTheWords(string? model,
        string? effort, string words)
    {
        await using var host = await StartAsync(Answering("Hello."), llm: Llm);
        var live = await host.RunToTheEndAsync();
        new RunStore(host.RunsFolder).Save(live with
        {
            AskedModel = model,
            AskedEffort = effort
        });
        int filesBefore = Directory.GetFiles(host.RunsFolder, "*", SearchOption.AllDirectories).Length;

        using var response = await host.StartRunAsync(kind: RunKind.Replay);

        var answer = await response.Content.ReadAsStringAsync();
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), answer);
        Assert.That(answer, Does.Contain(live.Id).And.Contain(words).And.Contain("off, low, medium, high"));
        Assert.That(Directory.GetFiles(host.RunsFolder, "*", SearchOption.AllDirectories),
            Has.Length.EqualTo(filesBefore));
    }

    /// <summary>
    /// A live run on a pair, its replay and two re-grades one after the other all carry the pair, the second re-grade
    /// run after the pair's profile has left the host.
    /// </summary>
    [Test]
    public async Task ALiveRunOnAPair_ItsReplay_AndTwoRegrades_AllCarryThePair()
    {
        await using var before = await StartAsync(Answering("Hello."), Judging(), criterion: Criterion, llm: Llm);
        var live = await before.RunToTheEndAsync(model: "qwen", effort: "off");
        var replay = await before.RunToTheEndAsync(RunKind.Replay);
        using var first = await before.Client.PostAsync(RegradeOf(live.Id), null);
        var regrade = await before.EndedAsync(first.Headers.Location!);
        await using var after = await StartAsync(Answering("Hello."), Judging(), criterion: Criterion,
            sameFoldersAs: before);

        using var second = await after.Client.PostAsync(RegradeOf(regrade.Id), null);
        var regradeOfIt = await after.EndedAsync(second.Headers.Location!);

        Assert.That(new[] { live, replay, regrade, regradeOfIt }.Select(run => (run.AskedModel, run.AskedEffort)),
            Is.All.EqualTo(("qwen", "off")));
        Assert.That(regradeOfIt.Status, Is.EqualTo(RunStatus.Finished), regradeOfIt.StoppedBecause);
    }

    /// <summary>The address a run is re-graded at.</summary>
    private static string RegradeOf(string id) => $"/v1/admin/evals/runs/{id}/regrade";

    /// <summary>A judge's model that marks every criterion met.</summary>
    private static FakeChatClient Judging() => Answering("""{"reason":"It greets them.","met":true}""");
}
