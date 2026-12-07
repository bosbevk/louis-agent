using System.Net;
using System.Text;
using LouisAgent.Core.Delegation.Addresses;
using LouisAgent.Evals.Contracts.Runs;
using LouisAgent.Evals.Contracts.Runs.Models;
using LouisAgent.Evals.Files;
using LouisAgent.Evals.Runs.Store;

namespace LouisAgent.Api.Evals.Tests.Runs;

/// <summary>
/// A run whose call to the agent dies because the host is shutting down is left in its file as it was, whatever the
/// call died of. A shutdown doesn't always reach the run as a cancellation: the answer's stream can break
/// first, with an <see cref="IOException"/>, and the run was then kept as could not finish with no reason. Which of
/// the two came first was a race, so <c>ARunCutByTheHostsShutdown_IsLeftAsItWas</c> failed once in a while.
/// </summary>
public class RunWorkCutTests
{
    private static readonly DateTimeOffset Started = new(2026, 11, 28, 21, 49, 33, TimeSpan.Zero);
    private static readonly ResolvedModel OnHaiku = new("anthropic", "claude-haiku-5-5", "medium");
    private static readonly RunModels Models = new(OnHaiku, OnHaiku);

    private string _folder = null!;

    /// <summary>A folder of its own for the run's file.</summary>
    [SetUp]
    public void MakeFolder() => _folder = Directory.CreateTempSubdirectory("louis-run-work-").FullName;

    /// <summary>The folder goes when the test is through.</summary>
    [TearDown]
    public void DeleteFolder() => Directory.Delete(_folder, recursive: true);

    /// <summary>
    /// An answer's stream that breaks as a host's shutdown breaks it, having first set the signal given.
    /// </summary>
    private sealed class BrokenByShutdown(CancellationTokenSource shutdown) : MemoryStream
    {
        /// <summary>Sets the shutdown's signal, then fails as the stream did: no cancellation, a broken read.</summary>
        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            shutdown.Cancel();
            throw new IOException();
        }
    }

    /// <summary>A sessions API that opens a session, then answers a message with the stream given.</summary>
    private static HttpClient SessionsApi(Stream answer) => new(new StubHandler(request =>
        request.RequestUri!.AbsolutePath.EndsWith("/messages", StringComparison.Ordinal)
            ? new HttpResponseMessage(HttpStatusCode.OK) { Content = new StreamContent(answer) }
            : new HttpResponseMessage(HttpStatusCode.Created)
            {
                Content = new StringContent("""{"session_id":"sess_1"}""", Encoding.UTF8, "application/json")
            }))
    { BaseAddress = new Uri("http://localhost/") };

    /// <summary>One run of one conversation, played under the signals given, with what it was kept as after.</summary>
    private async Task<EvalRun> PlayedUnderAsync(Stream answer, RunSignals signals)
    {
        var store = new RunStore(_folder);
        var work = new RunWork(store, new FakeChatClient([]), Models, () => SessionsApi(answer), recordings: null,
            TimeProvider.System);
        var started = new EvalRun("20261128-214933-greets", "greets", "an-eval-agent", OnHaiku, OnHaiku, RunKind.Live,
            1, Started, []);
        var file = new EvalFile(new AgentAddress("an-eval-agent", null),
            [new Conversation("greets", [new Turn("Hello")])]);

        try
        {
            await work.For(started, file)(signals);
        }
        // What the work hands on is the desk's to judge; this test reads what was kept.
        catch (Exception) when (signals.Playing.IsCancellationRequested)
        {
        }
        catch (IOException)
        {
        }

        return store.Find(started.Id)!;
    }

    /// <summary>The stream breaks as the host shuts down: the run is left running, so it reads as cut off.</summary>
    [Test]
    public async Task ACallThatDiesOfTheShutdown_LeavesTheRunAsItWas()
    {
        using var shutdown = new CancellationTokenSource();
        var signals = new RunSignals(shutdown.Token, CancellationToken.None);

        var kept = await PlayedUnderAsync(new BrokenByShutdown(shutdown), signals);

        Assert.Multiple(() =>
        {
            Assert.That(kept.Status, Is.EqualTo(RunStatus.Running));
            Assert.That(kept.EndedAt, Is.Null);
        });
    }

    /// <summary>The same break while a person's stop is what cancelled the run is kept as stopped.</summary>
    [Test]
    public async Task ACallThatDiesOfAPersonsStop_IsKeptAsStopped()
    {
        using var stop = new CancellationTokenSource();
        var signals = new RunSignals(stop.Token, stop.Token);

        var kept = await PlayedUnderAsync(new BrokenByShutdown(stop), signals);

        Assert.That(kept.Status, Is.EqualTo(RunStatus.Stopped));
    }

    /// <summary>
    /// A run that finishes keeps its end through the desk's end step, once, and nothing before its end goes through
    /// it: the path a finished run's next start depends on.
    /// </summary>
    [Test]
    public async Task AFinishedRunsEnd_IsKeptThroughTheDesksEndStep()
    {
        var store = new RunStore(_folder);
        var keptAtTheEnd = new List<RunStatus>();
        var graded = new EvalRun("20261128-214933-greets", "greets", "an-eval-agent", OnHaiku, OnHaiku, RunKind.Live,
            1, Started, [])
        {
            Status = RunStatus.Finished
        };
        var regrade = new EvalRun("20261128-215000-greets", "greets", "an-eval-agent", OnHaiku, OnHaiku,
            RunKind.Regrade, 1, Started, [])
        { RegradeOf = graded.Id };
        var signals = new RunSignals(CancellationToken.None, CancellationToken.None)
        {
            End = keep =>
            {
                keep();
                keptAtTheEnd.Add(store.Find(regrade.Id)!.Status);
            }
        };
        var work = new RunWork(store, new FakeChatClient([]), Models, () => SessionsApi(Stream.Null),
            recordings: null, TimeProvider.System);

        await work.ForRegrade(regrade, graded, Greets())(signals);

        Assert.That(keptAtTheEnd, Is.EqualTo(new[] { RunStatus.Finished }));
    }

    /// <summary>The eval every test here plays: one conversation that says hello.</summary>
    private static EvalFile Greets() =>
        new(new AgentAddress("an-eval-agent", null), [new Conversation("greets", [new Turn("Hello")])]);

    /// <summary>
    /// A run that ends, stopped by a person or unable to finish, keeps its end through the desk's end step, once, so
    /// the desk is freed in the same step as the end is written.
    /// </summary>
    [TestCase(true, RunStatus.Stopped)]
    [TestCase(false, RunStatus.CouldNotFinish)]
    public async Task ARunsEnd_IsKeptThroughTheDesksEndStep(bool byAPerson, RunStatus ended)
    {
        using var cut = new CancellationTokenSource();
        var keptAtTheEnd = new List<RunStatus>();
        var store = new RunStore(_folder);
        var signals = new RunSignals(cut.Token, byAPerson ? cut.Token : CancellationToken.None)
        {
            End = keep =>
            {
                keep();
                keptAtTheEnd.Add(store.Find("20261128-214933-greets")!.Status);
            }
        };

        await PlayedUnderAsync(new BrokenByShutdown(byAPerson ? cut : new CancellationTokenSource()), signals);

        Assert.That(keptAtTheEnd, Is.EqualTo(new[] { ended }));
    }

    /// <summary>The same break with no shutdown and no stop is a failure, kept as could not finish.</summary>
    [Test]
    public async Task ACallThatDiesOfNothingOfOurs_IsKeptAsCouldNotFinish()
    {
        using var unrelated = new CancellationTokenSource();
        var signals = new RunSignals(CancellationToken.None, CancellationToken.None);

        var kept = await PlayedUnderAsync(new BrokenByShutdown(unrelated), signals);

        Assert.That(kept.Status, Is.EqualTo(RunStatus.CouldNotFinish));
    }
}
