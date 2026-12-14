using System.Net.Http.Json;
using LouisAgent.Api.Evals.Config;
using LouisAgent.Api.Evals.Tests.Audit;
using LouisAgent.Api.Site;
using LouisAgent.Api.Testing;
using LouisAgent.Core.Config;
using LouisAgent.Core.Hosting;
using LouisAgent.Core.Sessions.Replay.Store;
using LouisAgent.Evals.Contracts.Api;
using LouisAgent.Evals.Contracts.Runs;
using LouisAgent.Evals.Contracts.Runs.Json;
using LouisAgent.Evals.Contracts.Runs.Models;
using LouisAgent.Evals.Runs;
using LouisAgent.Evals.Runs.Store;
using LouisAgent.Testing.Audit;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;

namespace LouisAgent.Api.Evals.Tests;

/// <summary>
/// The API in memory with the evals mapped beside it, as a site's program maps them: a test identity whose folder
/// holds an eval of one conversation, a model for the agent and one for the judge, and a data folder and a
/// recordings folder of its own. A run reaches the agent at the test server, the program's own address in a test.
/// </summary>
internal sealed class EvalsTestHost : IAsyncDisposable
{
    /// <summary>The admin key every eval route asks for.</summary>
    public const string AdminKey = "evals-admin-key";

    /// <summary>The test identity's name, which the eval proves.</summary>
    public const string Agent = "an-eval-agent";

    /// <summary>The eval's name, its file's name.</summary>
    public const string Eval = "greets";

    /// <summary>The judge the host's settings resolve to, which every run it grades records.</summary>
    public static readonly ResolvedModel JudgeModel = new("anthropic", "judge-model", "high");

    /// <summary>The model the test host's agent runs on: the settings' defaults, resolved.</summary>
    public static readonly ResolvedModel HostModel = new("anthropic", "claude-haiku-5-5", "medium");

    private readonly WebApplication _app;
    private readonly bool _ownsFolders;

    private EvalsTestHost(WebApplication app, Folders folders, bool ownsFolders)
    {
        _app = app;
        _ownsFolders = ownsFolders;
        Kept = folders;
        Client = app.GetTestClient();
        Client.DefaultRequestHeaders.Add("x-api-key", AdminKey);
    }

    /// <summary>A client of the API, with the admin's key on every request.</summary>
    public HttpClient Client { get; }

    /// <summary>Where this host keeps its runs and its recordings.</summary>
    public Folders Kept { get; }

    /// <summary>The runs' folder under the data folder.</summary>
    public string RunsFolder => Path.Combine(Kept.Data!, "evals", "runs");

    /// <summary>
    /// The API started with the evals: a data folder and a recordings folder unless a test says there is none, the
    /// eval's one turn with this criterion when one is given, the folders of an earlier host when one is named, and
    /// when a page is named, its conversation on that page and this assembly's pages as the site. When the audit
    /// coverage runs it, the API's key is on and sent by the runner, the record is the coverage's sink, and the agent
    /// holds the desk's tools.
    /// </summary>
    public static async Task<EvalsTestHost> StartAsync(IChatClient agentModel, IChatClient? judgeModel = null,
        bool withDataFolder = true, bool withRecordings = true, string? criterion = null,
        EvalsTestHost? sameFoldersAs = null, string? page = null, LlmSettings? llm = null,
        AuditedRuns? audited = null)
    {
        var folders = sameFoldersAs?.Kept ?? new Folders(
            withDataFolder ? Directory.CreateTempSubdirectory("evals-data-").FullName : null,
            withRecordings ? Directory.CreateTempSubdirectory("evals-recordings-").FullName : null);
        var judge = judgeModel ?? new FakeChatClient();
        var replaying = folders.Recordings is null
            ? judge
            : new JudgeReplay(judge, new ReplayStore(folders.Recordings));
        var options = new EvalsOptions { DataFolder = folders.Data };
        var app = ApiTestHost.Build(apiKey: audited?.ApiKey, adminKey: AdminKey, model: agentModel,
            morePacks: audited is null ? null : [HostAuditTools.Pack],
            moreIdentities: [Identity(criterion, page, audited is not null)],
            services: (builder, host) => builder.AddLouisAgentEvals(host, replaying, JudgeModel, options,
                llm ?? new LlmSettings(), services => CreateRunnersClient(services, audited)),
            routes: api => api.MapLouisAgentEvals(AdminKey), replayDirectory: folders.Recordings, llm: llm,
            audit: audited?.Sink);
        // A conversation that names a page needs a site to read it from: this assembly's pages.
        if (page is not null) app.MapLouisAgentSite(typeof(EvalsTestHost).Assembly, _ => { });
        await app.StartAsync();
        return new EvalsTestHost(app, folders, ownsFolders: sameFoldersAs is null);
    }

    /// <summary>
    /// The profiles the host's engines have been built on so far: each one's key, which names its model profile after
    /// <c>llm:</c> when it isn't the host's own.
    /// </summary>
    public IReadOnlyCollection<string> BuiltProfiles =>
        _app.Services.GetRequiredService<AgentHostContext>().Engines.Profiles;

    /// <summary>
    /// Starts a run of the eval, live with one repeat unless a test says otherwise, on the pair a test names or on
    /// the host's own.
    /// </summary>
    public Task<HttpResponseMessage> StartRunAsync(int repeats = 1, RunKind kind = RunKind.Live,
        string? model = null, string? effort = null)
    {
        var request = new StartRunRequest(kind, repeats, model, effort);
        return Client.PostAsJsonAsync($"/v1/admin/evals/{Eval}/runs", request, RunJson.Options);
    }

    /// <summary>A run started and read until it has ended; the start must be accepted.</summary>
    public async Task<EvalRun> RunToTheEndAsync(RunKind kind = RunKind.Live, string? model = null,
        string? effort = null)
    {
        using var started = await StartRunAsync(kind: kind, model: model, effort: effort);
        Assert.That(started.IsSuccessStatusCode, Is.True, await started.Content.ReadAsStringAsync());
        return await EndedAsync(started.Headers.Location!);
    }

    /// <summary>The run at this address, read until it has ended.</summary>
    public async Task<EvalRun> EndedAsync(Uri location)
    {
        for (int tries = 0; tries < 500; tries++)
        {
            var run = await RunAtAsync(location);
            if (run.Status != RunStatus.Running) return run;
            await Task.Delay(20);
        }

        throw new TimeoutException($"The run at {location} never ended.");
    }

    /// <summary>The run at this address, as the API sends it.</summary>
    public async Task<EvalRun> RunAtAsync(Uri location) =>
        (await Client.GetFromJsonAsync<EvalRun>(location, RunJson.Options))!;

    /// <summary>
    /// The server shuts down as a real host does, stopping first so a run going is cut off and has ended before
    /// anything is let go; then the folders go with it when this host made them.
    /// </summary>
    public async ValueTask DisposeAsync()
    {
        // A dispose alone never stops the hosted services, so a cut run would go on, meet the disposed server and save
        // itself as failed, sometimes while the folders are being deleted.
        await _app.StopAsync();
        await _app.DisposeAsync();
        if (!_ownsFolders) return;

        foreach (string? folder in new[] { Kept.Data, Kept.Recordings })
            if (folder is not null && Directory.Exists(folder))
                Directory.Delete(folder, recursive: true);
    }

    /// <summary>A model that answers every call with this text, counting the calls in this box.</summary>
    public static FakeChatClient Answering(string text, Count? count = null) =>
        new(Enumerable.Repeat<Func<IList<ChatMessage>, ChatResponse>>(_ =>
        {
            if (count is not null) count.Calls++;
            return new ChatResponse(new ChatMessage(ChatRole.Assistant, text));
        }, 20).ToArray());

    /// <summary>
    /// The runner's client of the program's own API: the test server's; when the audit coverage runs, one that sends the
    /// API's key as the program's does and opens its sessions with the desk's toolset.
    /// </summary>
    private static HttpClient CreateRunnersClient(IServiceProvider services, AuditedRuns? audited)
    {
        var server = (TestServer)services.GetRequiredService<IServer>();
        if (audited is null) return server.CreateClient();

        var client = new HttpClient(new DeskToolsHandler(server.CreateHandler())) { BaseAddress = server.BaseAddress };
        client.DefaultRequestHeaders.Add("x-api-key", audited.ApiKey);
        return client;
    }

    /// <summary>
    /// The test identity, its voice and its one eval, its conversation on a page if one is named, holding the audit
    /// coverage's desk tools when it is made for that.
    /// </summary>
    private static FakeIdentity Identity(string? criterion, string? page, bool withDeskTools)
    {
        string criteria = criterion is null ? "" : $$""","criteria":["{{criterion}}"]""";
        string on = page is null ? "" : $",\"page\":\"{page}\"";
        string turns = $$"""[{"ask":"Hello?","facts":["no-error"]{{criteria}}}]""";
        return new FakeIdentity(Agent, packs: withDeskTools ? [HostAuditTools.ToolsetName] : null,
            provider: new FakePrompts(new Dictionary<string, string>
            {
                [$"agents/{Agent}/voice.md"] = "# An eval agent\n\nYou greet people.\n",
                [$"agents/{Agent}/{Eval}.eval.json"] =
                $$"""{"agent":"{{Agent}}","conversations":[{"id":"hello"{{on}},"turns":{{turns}}}]}"""
            }));
    }

    /// <summary>Where a host keeps its runs and its recordings, or none.</summary>
    public sealed record Folders(string? Data, string? Recordings);

    /// <summary>How many times a model was called.</summary>
    public sealed class Count
    {
        /// <summary>The calls so far.</summary>
        public int Calls { get; set; }
    }
}
