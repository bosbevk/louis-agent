using System.Text.Json;
using LouisAgent.Api.Config;
using LouisAgent.Api.Config.Settings;
using LouisAgent.Core.Agent.Catalog;
using LouisAgent.Core.Config.Settings;
using LouisAgent.Core.Hosting;
using LouisAgent.Core.Sessions.Replay.Store;
using LouisAgent.Evals.Contracts.Runs;
using LouisAgent.Evals.Files;
using LouisAgent.Evals.Grading;
using LouisAgent.Evals.Runs;
using LouisAgent.Evals.Runs.Store;
using LouisAgent.Evals.Sessions;
using LouisAgent.Testing.Audit;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using NUnit.Framework;

namespace LouisAgent.Api.Evals.Testing;

/// <summary>
/// Plays an eval back from the recordings kept in git, on a product's own API in memory, and holds that every fact of
/// every turn is met. Nothing calls a model and no key is needed, so a site's tests run it on every change: a change
/// to the agent asks the recording something it doesn't hold, and the test fails saying a live run is needed.
/// </summary>
/// <remarks>
/// Fowler's self-initializing fake, read back: the recording is made by a live run, and a miss is how it is found to
/// be stale. Only the facts are told, by code; the criteria want the judge, whose answers this replay leaves alone.
/// The product's API is built on its own catalogue and the settings its container runs with, so the agent asked is
/// the one its visitors get, and the run asks it over the sessions API with the key, as the eval routes do.
/// </remarks>
/// <seealso href="https://martinfowler.com/bliki/SelfInitializingFake.html">Fowler: Self Initializing Fake</seealso>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0134-an-eval-is-one-file-of-conversations.md">ADR 0134: an eval is one file of conversations</seealso>
public static class EvalReplay
{
    private const string Key = "eval-replay-key";

    /// <summary>The setting the API's own key is read from.</summary>
    private const string ApiKeySetting = $"{ApiSettingsBinding.Section}:{nameof(ApiSettings.ApiKey)}";

    /// <summary>
    /// The eval replayed from its recordings on the product's catalogue, services and settings, each conversation its
    /// recordings hold, whose ids it answers so a test can say which it expects; any fact not met, or a
    /// recording that is missing or out of date, fails the test with a plain reason. The catalogue is made once the
    /// settings are set, since a pack reads its own when it is made.
    /// </summary>
    public static async Task<IReadOnlyList<string>> AssertFactsMetAsync(Func<AgentCatalog> catalog,
        HostServices services,
        IReadOnlyDictionary<string, string> settings, string eval, string recordings)
    {
        string kept = CopyRecordings(recordings);
        // A pack reads its own settings from the process, so they are set for the replay and put back after.
        var before = settings.Keys.ToDictionary(name => name, Environment.GetEnvironmentVariable);
        foreach (var (name, value) in settings) Environment.SetEnvironmentVariable(name, value);
        try
        {
            var recorded = ReadRecordedTrials(kept);
            if (recorded.Count == 0)
                Assert.Fail($"Nothing is recorded in {recordings}: a live run of '{eval}' is needed.");

            var run = await ReplayAsync(catalog(), services, settings, eval, kept, recorded);
            if (run.Status != RunStatus.Finished)
                Assert.Fail($"The replay of '{eval}' could not finish: {run.StoppedBecause}");

            var unmet = ListUnmet(run);
            if (unmet.Count > 0)
                Assert.Fail($"Facts not met in the replay of '{eval}':\n  {string.Join("\n  ", unmet)}");
            return [.. run.Conversations.Select(conversation => conversation.Id)];
        }
        finally
        {
            foreach (var (name, value) in before) Environment.SetEnvironmentVariable(name, value);
            Directory.Delete(kept, recursive: true);
        }
    }

    /// <summary>The eval's conversations replayed, facts only, on the product's API in memory.</summary>
    private static async Task<EvalRun> ReplayAsync(AgentCatalog catalog, HostServices services,
        IReadOnlyDictionary<string, string> settings, string eval, string kept, IReadOnlyList<string> recorded)
    {
        // Core's settings bound from the given keys (Agent:HostTimeZone, Llm:Profile), as the product's builder binds
        // them.
        var given = settings.Select(setting => KeyValuePair.Create(setting.Key, (string?)setting.Value)).ToList();
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(given).Build();
        var core = CoreSettingsBinding.From(configuration);
        core.Agent.ReplayDirectory = kept;
        // Each played-back call is recorded as a product host records it, here in memory, so no file is left behind.
        HostServices audited = services with { Audit = InMemoryAuditSink.Shared };
        var host = AgentHost.Build(core, audited.ClientFactory(), catalog, audited);

        var file = EvalCatalog.Read(catalog).Find(eval);
        Assert.That(file, Is.Not.Null, $"The catalogue holds no eval named '{eval}'.");
        // Only the conversations the recordings hold are replayed: one with none recorded has nothing to play back.
        var held = ReadRecordedConversations(recorded);
        var factsOnly = KeepFactsOnly(file!, held);

        // The product's API as its program builds it, on a test server, behind a proxy that forwards the caller's
        // address as a deployed site is. Its environment is Production and its content root the application's own
        // folder (AppContext.BaseDirectory, the test project's output folder), whatever an ASPNETCORE_ or DOTNET_
        // variable says. It is built empty, so no settings file, environment variable or user secret is ever read,
        // and the API's configuration holds only the settings handed in (Api:Door too) and the replay's key, which
        // wins. The packs read their settings from the process's environment, where the replay writes the handed
        // settings for its run and puts them back after.
        var pinned = new WebApplicationOptions
        {
            EnvironmentName = Environments.Production,
            ContentRootPath = AppContext.BaseDirectory,
            ApplicationName = typeof(EvalReplay).Assembly.GetName().Name
        };
        var builder = WebApplication.CreateEmptyBuilder(pinned);
        // The replay's key goes in a source of its own after the given settings, so it wins over one the product holds.
        builder.Configuration.AddInMemoryCollection(given);
        builder.Configuration.AddInMemoryCollection([KeyValuePair.Create(ApiKeySetting, (string?)Key)]);
        builder.WebHost.UseTestServer();
        // The empty builder brings no routing for the API's routes, and no forwarded headers, which a deployed site's
        // ForwardedHeaders_Enabled turns on: the caller's address and scheme from any proxy, as ASP.NET's own setup has.
        builder.Services.AddRouting();
        var behindAProxy = new ForwardedHeadersOptions
        {
            ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto
        };
        behindAProxy.KnownIPNetworks.Clear();
        behindAProxy.KnownProxies.Clear();
        builder.AddLouisAgentApi(host);
        await using var app = builder.Build();
        app.UseForwardedHeaders(behindAProxy);
        app.UseLouisAgentKey();
        app.MapLouisAgentApi(host);
        await app.StartAsync();
        var http = app.GetTestClient();
        http.DefaultRequestHeaders.Add("x-api-key", Key);

        // The run the recordings came from, and as many repeats as they hold, on the host's model with no judge.
        string replayOf = recorded[0][..recorded[0].IndexOf('/')];
        var agentModel = ResolvedModels.From(host.Llm);
        var started = new EvalRun(new RunId(DateTimeOffset.UtcNow, eval).Text, eval, file!.Agent.ToString(),
            agentModel, null, RunKind.Replay, recorded.Count / Math.Max(1, held.Count), DateTimeOffset.UtcNow, [])
        {
            ReplayOf = replayOf
        };
        var player = new ConversationPlayer(new SessionClient(http), new PageClient(http, new ReplayStore(kept)),
            new Judge(new NoJudge()));
        return await new EvalRunner(player, TimeProvider.System).RunAsync(started, factsOnly, _ => Task.CompletedTask);
    }

    /// <summary>
    /// The eval's conversations its recordings hold, with their criteria left out, so only code tells the turns.
    /// </summary>
    private static EvalFile KeepFactsOnly(EvalFile file, IReadOnlySet<string> held) => file with
    {
        Conversations = file.Conversations.Where(conversation => held.Contains(conversation.Id))
            .Select(conversation => conversation with
            {
                Turns = conversation.Turns.Select(turn => turn with { Criteria = [] }).ToList()
            }).ToList()
    };

    /// <summary>Every fact not met, with the conversation, the repeat and what code saw.</summary>
    private static IReadOnlyList<string> ListUnmet(EvalRun run) =>
        run.Conversations.SelectMany(conversation => conversation.Repeats.SelectMany(repeat => repeat.Turns
                .SelectMany(turn => turn.Facts).Where(mark => !mark.Met)
                .Select(mark => $"{conversation.Id}.{repeat.Number}: {mark.Text} ({mark.Reason})")))
            .ToList();

    /// <summary>
    /// The conversations the recorded trials are of: a trial is named <c>{run}/{conversation}.{repeat}</c>.
    /// </summary>
    private static IReadOnlySet<string> ReadRecordedConversations(IReadOnlyList<string> trials) => trials
        .Select(trial => trial[(trial.IndexOf('/') + 1)..trial.LastIndexOf('.')])
        .ToHashSet(StringComparer.Ordinal);

    /// <summary>The trials a recordings folder holds, by name, in order.</summary>
    private static IReadOnlyList<string> ReadRecordedTrials(string folder)
    {
        string trials = Path.Combine(folder, "trials");
        if (!Directory.Exists(trials)) return [];

        return Directory.EnumerateFiles(trials, "*.jsonl").Select(File.ReadLines).Select(lines => lines.First())
            .Select(line => JsonDocument.Parse(line).RootElement.GetProperty("trial").GetString()!)
            .Distinct().Order(StringComparer.Ordinal).ToList();
    }

    /// <summary>A copy of the recordings, so a replay never writes into the folder git keeps.</summary>
    private static string CopyRecordings(string recordings)
    {
        string copy = Directory.CreateTempSubdirectory("eval-replay-").FullName;
        if (!Directory.Exists(recordings)) return copy;

        foreach (string file in Directory.EnumerateFiles(recordings, "*", SearchOption.AllDirectories))
        {
            string target = Path.Combine(copy, Path.GetRelativePath(recordings, file));
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            File.Copy(file, target);
        }

        return copy;
    }

    /// <summary>A judge's model for a replay that marks no criterion, so it is never called.</summary>
    private sealed class NoJudge : IChatClient
    {
        /// <summary>Never called: the replay tells the facts only.</summary>
        public Task<ChatResponse> GetResponseAsync(IEnumerable<ChatMessage> messages, ChatOptions? options = null,
            CancellationToken cancellationToken = default) => throw new NotSupportedException();

        /// <summary>Never called, for the same reason.</summary>
        public IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(IEnumerable<ChatMessage> messages,
            ChatOptions? options = null, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        /// <summary>Has no services to offer.</summary>
        public object? GetService(Type serviceType, object? serviceKey = null) => null;

        /// <summary>Nothing to clean up.</summary>
        public void Dispose()
        {
        }
    }
}
