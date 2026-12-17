using System.Net;
using System.Net.Http.Json;
using System.Text;
using LouisAgent.Abstractions.Tools;
using LouisAgent.Api.Config.Limits;
using LouisAgent.Api.Contracts.Git.Requests;
using LouisAgent.Api.Contracts.Workspace;
using LouisAgent.Api.Endpoints.Git;
using LouisAgent.Testing.Logging;
using LouisAgent.Testing.Stopping;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace LouisAgent.Api.IntegrationTests.Endpoints.Git.Running;

/// <summary>
/// What stops the API's git: its time limit, whatever a hook left running, and for a read the client that asked for it
/// leaving. A change is never stopped by its client, so it always ends whole.
/// </summary>
[Category("Integration")]
public class GitStopTests
{
    /// <summary>The time git is given in the tests about its limit, far less than a hook's loop takes.</summary>
    private static readonly TimeSpan GitLimit = TimeSpan.FromSeconds(3);

    /// <summary>How long a hook's loop ticks, in seconds, when nothing stops it.</summary>
    private const int Outlives = 25;

    /// <summary>Enough branches that listing them all outlasts the client, since git is asked about each.</summary>
    private const int ManyBranches = 1500;

    private TempGitRepo _repo = null!;
    private TickFile _ticks = null!;

    /// <summary>A fresh repository, with a file ready to commit.</summary>
    [SetUp]
    public void SetUp()
    {
        _repo = new TempGitRepo();
        _ticks = new TickFile(_repo.Path);
        _repo.Write("notes.md", "Notes\n");
        _repo.Git("add", "notes.md");
    }

    /// <summary>The repository goes with the test, unless something that wasn't stopped still holds it.</summary>
    [TearDown]
    public void TearDown()
    {
        try
        {
            _repo.Dispose();
        }
        catch (Exception held) when (held is IOException or UnauthorizedAccessException)
        {
        }
    }

    /// <summary>
    /// A hook that leaves a loop running holds git's output open long after git ended, and the answer still comes at
    /// the limit, with the loop stopped.
    /// </summary>
    [Test]
    public async Task AHookThatLeavesALoop_EndsAtTheLimit()
    {
        _repo.PlantHook("post-commit", $"({TickFile.BashLoop(Outlives)}) &");

        await AssertTheCommitAnswersInTimeWithAsync("git timed out after 3s.");

        Assert.That(await _ticks.IsGrowingAsync(), Is.False, "the loop still runs");
    }

    /// <summary>
    /// The answer comes in time too when what the hook left is out of the API's reach, and says it may still be
    /// running.
    /// </summary>
    [Test]
    public async Task AHookWhoseLoopIsOutOfReach_StillAnswersInTime()
    {
        Assume.That(OperatingSystem.IsWindows(), Is.False, "a program on Windows can't leave the API's job this way");
        var found = ProcessRunner.Run("setsid", ["true"], _repo.Path, TimeSpan.FromSeconds(10), ChildAccount.Host);
        Outside.Tool(found.ExitCode == 0, $"setsid is not installed: {found.Output}");
        _repo.PlantHook("post-commit", $"setsid sh -c '{TickFile.BashLoop(Outlives)}' &");

        string answer = await AssertTheCommitAnswersInTimeWithAsync("may still be running");

        Assert.That(answer, Does.Not.Contain("git timed out"));
        Assert.That(await _ticks.IsGrowingAsync(), Is.True, "the loop was stopped, so it wasn't out of reach");
    }

    /// <summary>A read whose client already left asks git nothing.</summary>
    [Test]
    public void AReadAlreadyStopped_EndsAsStopped()
    {
        var git = new GitRunner(new ApiLimits());
        var engine = ApiTestHost.BareHost().Engine;

        Assert.That(async () => await git.ReadAsync(engine, ["status"], new CancellationToken(canceled: true)),
            Throws.InstanceOf<OperationCanceledException>());
    }

    /// <summary>A read stops when its client leaves, and the log holds no error for it.</summary>
    [Test]
    public async Task ARead_StopsWithItsClient_AndLogsNoError()
    {
        MakeBranches(ManyBranches);
        using var log = new KeptLog();
        var request = new WatchedRequest();
        await using var app = await StartOnAPortAsync(request, log);
        using var client = new HttpClient { BaseAddress = new Uri(app.Urls.Single()) };
        using var leaves = new CancellationTokenSource();

        var answer = client.GetAsync("/v1/git/branches", leaves.Token);
        await request.Came.WaitAsync(StartedCall.StopLimit);
        await Task.Delay(TimeSpan.FromMilliseconds(300));
        await leaves.CancelAsync();

        Assert.That(async () => await answer, Throws.InstanceOf<OperationCanceledException>());
        Assert.That(async () => await request.Ended.WaitAsync(StartedCall.StopLimit),
            Throws.InstanceOf<OperationCanceledException>(), "the read went on to its end");
        Assert.That(log.LinesFrom(LogLevel.Error), Is.Empty);
    }

    /// <summary>
    /// A commit whose client leaves while its hook runs is made all the same, and leaves no lock on the index.
    /// </summary>
    [Test]
    public async Task ACommitWhoseClientLeft_IsStillMade()
    {
        _repo.PlantHook("pre-commit", TickFile.BashLoop(times: 4));
        using var log = new KeptLog();
        var request = new WatchedRequest();
        await using var app = await StartOnAPortAsync(request, log);
        using var client = new HttpClient { BaseAddress = new Uri(app.Urls.Single()) };
        using var leaves = new CancellationTokenSource();

        var answer = client.PostAsJsonAsync("/v1/git/commits", new GitCommitRequest("Add notes"), WorkspaceJson.Web,
            leaves.Token);
        await _ticks.WaitForFirstTickAsync();
        await leaves.CancelAsync();

        Assert.That(async () => await answer, Throws.InstanceOf<OperationCanceledException>());
        Assert.That(async () => await request.Ended.WaitAsync(TimeSpan.FromSeconds(30)), Throws.Nothing);
        Assert.That(_repo.Git("log", "-1", "--format=%s").Trim(), Is.EqualTo("Add notes"));
        Assert.That(File.Exists(Path.Combine(_repo.Path, ".git", "index.lock")), Is.False, "the index is locked");
        Assert.That(log.LinesFrom(LogLevel.Error), Is.Empty);
    }

    /// <summary>
    /// Commits through an API that gives git the short limit, checks that the answer comes in time and holds this
    /// text, and hands the answer back.
    /// </summary>
    private async Task<string> AssertTheCommitAnswersInTimeWithAsync(string said)
    {
        await using var app = ApiTestHost.Build(workspaceRoot: _repo.Path,
            services: (builder, _) => builder.Services.AddSingleton(new ApiLimits { GitTimeout = GitLimit }));
        await app.StartAsync();

        var committing = app.GetTestClient()
            .PostAsJsonAsync("/v1/git/commits", new GitCommitRequest("Add notes"), WorkspaceJson.Web);
        await Task.WhenAny(committing, Task.Delay(StartedCall.StopLimit));

        Assert.That(committing.IsCompleted, Is.True, $"no answer in {StartedCall.StopLimit.TotalSeconds:0} s");
        using var response = await committing;
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
        string answer = await response.Content.ReadAsStringAsync();
        Assert.That(answer, Does.Contain(said));
        return answer;
    }

    /// <summary>The API on a real port, where a client that leaves closes its connection, its log kept here.</summary>
    private async Task<WebApplication> StartOnAPortAsync(WatchedRequest request, KeptLog log)
    {
        var app = ApiTestHost.Build(workspaceRoot: _repo.Path, onAPort: true, beforeTheGate: request.Watch,
            services: (builder, _) => builder.Logging.AddProvider(log));
        await app.StartAsync();
        return app;
    }

    /// <summary>Gives the repository this many branches at once, all on its first commit.</summary>
    private void MakeBranches(int count)
    {
        string first = _repo.Git("rev-parse", "HEAD").Trim();
        var refs = new StringBuilder("# pack-refs with: peeled fully-peeled sorted \n");
        for (int i = 0; i < count; i++) refs.Append($"{first} refs/heads/branch-{i:0000}\n");
        File.WriteAllText(Path.Combine(_repo.Path, ".git", "packed-refs"), refs.ToString());
    }

    /// <summary>The one request a test sends, watched from the server's side: when it came and how it ended.</summary>
    private sealed class WatchedRequest
    {
        private readonly TaskCompletionSource _came = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private readonly TaskCompletionSource _ended = new(TaskCreationOptions.RunContinuationsAsynchronously);

        /// <summary>The server has the request.</summary>
        public Task Came => _came.Task;

        /// <summary>The server is done with the request, or stopped or failed it.</summary>
        public Task Ended => _ended.Task;

        /// <summary>Watches every request the app gets from here on.</summary>
        public void Watch(IApplicationBuilder app) => app.Use(async (_, next) =>
        {
            _came.TrySetResult();
            try
            {
                await next();
                _ended.TrySetResult();
            }
            catch (Exception ended)
            {
                _ended.TrySetException(ended);
                throw;
            }
        });
    }
}
