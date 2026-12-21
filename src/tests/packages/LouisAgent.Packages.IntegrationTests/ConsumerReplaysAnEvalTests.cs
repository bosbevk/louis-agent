using static LouisAgent.Packages.IntegrationTests.PackedFramework;

namespace LouisAgent.Packages.IntegrationTests;

/// <summary>
/// A project outside the repository, built from the packed folder alone, records a live run of its own agent's eval
/// through its API's routes and replays it there, then replays the recording on disk in a process of its own with no
/// model, as a product keeps its evals. A recording that no longer answers, and a build without its eval file, fail
/// loudly.
/// </summary>
[Category("Integration")]
public class ConsumerReplaysAnEvalTests
{
    /// <summary>The eval's name, as its file names it and the replay's failure says it.</summary>
    private const string Eval = "night";

    /// <summary>The project's test that records a live run through the routes, then replays it through them.</summary>
    private const string RecordTest = "RecordsALiveRun_AndReplaysItThroughTheRoutes";

    /// <summary>The project's test that replays the recording on disk with no model, in a process of its own.</summary>
    private const string ReplayTest = "ReplaysTheRecordingOnDisk_WithNoModel";

    /// <summary>The project's test that starts the eval on a build without its file, which must be refused.</summary>
    private const string NotFoundTest = "WithoutItsEvalFile_AStartIsNotFound_AndRecordsNothing";

    /// <summary>Where the live run's recordings are kept in the project, as a product keeps them in git.</summary>
    private const string Recordings = "recordings";

    /// <summary>How the project file's line that embeds the eval file is told from the others.</summary>
    private const string EvalFileItem = ".eval.json";

    /// <summary>What a dotnet test run prints when one test ran and passed, its spaces taken down to one.</summary>
    private const string OnePassed = "Failed: 0, Passed: 1, Skipped: 0, Total: 1,";

    /// <summary>The four eval packages, which the project must restore as packages at this run's version.</summary>
    private static readonly string[] EvalPackages =
        ["LouisAgent.Evals.Contracts", "LouisAgent.Evals", "LouisAgent.Api.Evals", "LouisAgent.Api.Evals.Testing"];

    /// <summary>The project, written and its live run recorded once, for each test that needs the recording.</summary>
    private static readonly Lazy<string> Recorded = new(Record);

    /// <summary>
    /// The live run through the routes holds exactly the eval's one conversation with its facts met, its tool ran and
    /// its recordings are on disk, and its replay through the routes has the same marks; then, in a second process, the
    /// recording alone replays with a model that fails if called and hands back exactly that conversation. The four
    /// eval packages came from the folder as packages, at this run's version.
    /// </summary>
    [Test]
    public void AProjectOutside_RecordsAnEval_AndReplaysItWithNoModel()
    {
        string project = Recorded.Value;

        string replayed = RunDotnet(project, "test", "--filter", $"Name={ReplayTest}");

        var restored = ListRestoredPackages(project);
        Assert.Multiple(() =>
        {
            Assert.That(Collapsed(replayed), Does.Contain(OnePassed), replayed);
            foreach (string package in EvalPackages)
                Assert.That(restored, Does.Contain($"{package}/{PackedVersion}"));
        });
    }

    /// <summary>
    /// A recorded answer gone since the live run: the replay in its own process fails, saying a live run is needed, and
    /// never passes.
    /// </summary>
    [Test]
    public void AReplay_WhoseRecordedAnswerIsGone_FailsSayingALiveRunIsNeeded()
    {
        string answers = Path.Combine(Recorded.Value, Recordings, Eval, "answers");
        string answer = Directory.EnumerateFiles(answers).Order(StringComparer.Ordinal).First();
        string aside = Path.Combine(Root, "answer-set-aside.json");

        // The answer is set aside for this test only, so the others still replay the whole recording.
        File.Move(answer, aside);
        try
        {
            bool passed = TryRunDotnet(Recorded.Value, out string printed, "test", "--filter", $"Name={ReplayTest}");

            Assert.Multiple(() =>
            {
                Assert.That(passed, Is.False, printed);
                Assert.That(printed, Does.Contain("out of date and a live run is needed"));
            });
        }
        finally
        {
            File.Move(aside, answer);
        }
    }

    /// <summary>
    /// The same project built without its eval file, keeping the good recordings: its host starts, a start of the eval
    /// through the routes is not found and records nothing, and the replay fails naming the eval its catalogue lacks.
    /// </summary>
    [Test]
    public void AProjectWithoutItsEvalFile_RefusesItsStart_AndItsReplayNamesTheEvalMissing()
    {
        string project = Write("night-without-its-eval", withEvalFile: false);

        string refused = RunDotnet(project, "test", "--filter", $"Name={NotFoundTest}");
        CopyFolder(Path.Combine(Recorded.Value, Recordings), Path.Combine(project, Recordings));
        bool passed = TryRunDotnet(project, out string printed, "test", "--filter", $"Name={ReplayTest}");

        Assert.Multiple(() =>
        {
            Assert.That(Collapsed(refused), Does.Contain(OnePassed), refused);
            Assert.That(passed, Is.False, printed);
            Assert.That(printed, Does.Contain($"The catalogue holds no eval named '{Eval}'"));
        });
    }

    /// <summary>
    /// Writes the project and records its live run in a process of its own, failing with what it printed.
    /// </summary>
    private static string Record()
    {
        string project = Write(Eval);
        string recorded = RunDotnet(project, "test", "--filter", $"Name={RecordTest}");
        Assert.That(Collapsed(recorded), Does.Contain(OnePassed), recorded);
        return project;
    }

    /// <summary>
    /// What a run printed with each run of spaces taken down to one, so its summary reads the same however its numbers
    /// are padded.
    /// </summary>
    private static string Collapsed(string printed) =>
        string.Join(' ', printed.Split(' ', StringSplitOptions.RemoveEmptyEntries));

    /// <summary>Copies a folder and everything in it, as a person copies recordings into another checkout.</summary>
    private static void CopyFolder(string from, string to)
    {
        foreach (string file in Directory.EnumerateFiles(from, "*", SearchOption.AllDirectories))
        {
            string target = Path.Combine(to, Path.GetRelativePath(from, file));
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            File.Copy(file, target);
        }
    }

    /// <summary>
    /// Writes the project into a folder of this run's root, knowing only the packed folder and nuget.org: a night
    /// agent whose voice and eval file its assembly embeds, its own pack with one tool, and its three tests. Built
    /// without its eval file, it embeds only the voice, though the file stays on disk.
    /// </summary>
    private static string Write(string name, bool withEvalFile = true)
    {
        string project = Path.Combine(Root, name);
        Directory.CreateDirectory(project);
        WriteSources(project, Feed);

        var lines = ProjectFile().Split('\n').Where(line => withEvalFile || !line.Contains(EvalFileItem));
        File.WriteAllText(Path.Combine(project, "Night.Tests.csproj"), string.Join('\n', lines));
        foreach (var (file, text) in Files)
        {
            string path = Path.Combine(project, file);
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, text);
        }

        return project;
    }

    /// <summary>
    /// The project file: the two eval packages at this run's version, the embedded files' own package, whose build
    /// targets write the manifest the identity's prompts are read through, and NUnit.
    /// </summary>
    private static string ProjectFile() => $"""
        <Project Sdk="Microsoft.NET.Sdk">
          <PropertyGroup>
            <TargetFramework>{TargetFramework}</TargetFramework>
            <ImplicitUsings>enable</ImplicitUsings>
            <Nullable>enable</Nullable>
            <GenerateEmbeddedFilesManifest>true</GenerateEmbeddedFilesManifest>
          </PropertyGroup>
          <ItemGroup>
            <PackageReference Include="LouisAgent.Api.Evals" Version="{PackedVersion}" />
            <PackageReference Include="LouisAgent.Api.Evals.Testing" Version="{PackedVersion}" />
            <PackageReference Include="Microsoft.Extensions.FileProviders.Embedded" Version="11.0.0" />
            <PackageReference Include="Microsoft.NET.Test.Sdk" Version="17.14.0" />
            <PackageReference Include="NUnit" Version="4.3.2" />
            <PackageReference Include="NUnit3TestAdapter" Version="5.0.0" />
          </ItemGroup>
          <ItemGroup>
            <EmbeddedResource Include="agents\**\*.md" />
            <EmbeddedResource Include="agents\**\*.eval.json" />
            <None Update="appsettings.json" CopyToOutputDirectory="PreserveNewest" />
          </ItemGroup>
        </Project>
        """;

    /// <summary>The project's other files, by their paths in it, each written as it stands.</summary>
    private static readonly IReadOnlyDictionary<string, string> Files = new Dictionary<string, string>
    {
        ["appsettings.json"] = """
            {
              "Agent": { "RatesUrl": "" },
              "Llm": {
                "Profile": "scripted",
                "Profiles": { "scripted": { "Provider": "scripted", "Model": "night-model", "Alias": "night" } }
              }
            }
            """,
        ["agents/night/voice.md"] = """
            ---
            name: voice
            description: The night agent, who watches a yard and says what it saw.
            metadata:
              level: agent
              toolsets: yard
            ---
            # The night agent

            You watch the yard at night. Look before you answer, and say plainly what you saw.
            """,
        ["agents/night/night.eval.json"] = """
            {
              "agent": "night",
              "conversations": [
                {
                  "id": "first-round",
                  "turns": [
                    { "ask": "Is the yard quiet?", "facts": ["no-error", "used Look", "has-words"] }
                  ]
                }
              ]
            }
            """,
        ["Night.cs"] = """
            using System.ComponentModel;
            using LouisAgent.Abstractions.Packs;
            using LouisAgent.Abstractions.Tools;
            using LouisAgent.Core.Agent.Catalog;
            using LouisAgent.Core.Config;
            using LouisAgent.Core.Hosting.Builder;
            using LouisAgent.Core.Llm.Providers;
            using LouisAgent.Testing;
            using Microsoft.Extensions.AI;
            using Microsoft.Extensions.Configuration;
            using Microsoft.Extensions.FileProviders;

            namespace Night.Tests;

            // The night agent's eval, where its recordings and runs are kept, and the settings both processes run with.
            public static class Night
            {
                public const string Eval = "night";
                public const string Conversation = "first-round";
                public const string Key = "night-key";

                // Set by the recording, so a replay can tell it shares that process.
                public static bool RecordedInThisProcess { get; set; }

                // The project's own folder: the tests run from its bin/{configuration}/{framework}.
                private static string Project =>
                    Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", ".."));

                public static string Recordings => Path.Combine(Project, "recordings", Eval);

                public static string Data => Path.Combine(Project, "data");

                public static AgentCatalog Catalogue() =>
                    new LouisAgentBuilder().AddPack<NightPack>().AddIdentity<NightIdentity>().BuildCatalog();

                public static IReadOnlyDictionary<string, string> Settings() =>
                    new ConfigurationBuilder().AddJsonFile(Path.Combine(AppContext.BaseDirectory, "appsettings.json"))
                        .Build().AsEnumerable().Where(setting => setting.Value is not null)
                        .ToDictionary(setting => setting.Key, setting => setting.Value!);
            }

            // Who the night agent is: its voice and its eval embedded side by side, and its own pack.
            public sealed class NightIdentity : IAgentIdentity
            {
                public string Name => Night.Eval;
                public string? DefaultVoice => "night/voice";
                public IFileProvider Prompts { get; } = EmbeddedPrompts.Of(typeof(NightIdentity).Assembly);
                public IReadOnlyList<string> Packs => [NightPack.Toolset];
            }

            // The night agent's own pack: one tool that looks at the yard.
            public sealed class NightPack : IAgentPack
            {
                public const string Toolset = "yard";
                public string Name => Toolset;
                public IReadOnlyList<PackToolset> Toolsets { get; } =
                [
                    new(Toolset, "Looks at the yard", Skill: null, MissingSettings: _ => [],
                        CreateTools: _ => [new YardTools()], ToolTypes: [typeof(YardTools)]),
                ];
                public IFileProvider Prompts { get; } = new NullFileProvider();
                public IReadOnlyList<string> Requires => [];
            }

            public sealed class YardTools
            {
                [Description("Looks at the yard and says what is there.")]
                [ToolEffect(ReadOnly = true, Idempotent = true, OpenWorld = false)]
                public string Look() => "The yard is quiet.";
            }

            // The model of the live run: it looks at the yard first, then says what it saw.
            public sealed class ScriptedProvider : ILlmProvider
            {
                public string Name => "scripted";

                public IChatClient Create(LlmOptions options) =>
                    new FakeChatClient([.. Enumerable.Repeat<Func<IList<ChatMessage>, ChatResponse>>(Answer, 20)]);

                private static ChatResponse Answer(IList<ChatMessage> messages) =>
                    messages.SelectMany(message => message.Contents).OfType<FunctionResultContent>().LastOrDefault()
                        is { } seen
                        ? new ChatResponse(new ChatMessage(ChatRole.Assistant, $"All clear: {seen.Result}"))
                        : new ChatResponse(new ChatMessage(ChatRole.Assistant,
                            [new FunctionCallContent("call_1", "Look", new Dictionary<string, object?>())]));
            }

            // The model of a replay: any call to it fails, since only the recording may answer.
            public sealed class NoModelProvider : ILlmProvider
            {
                public string Name => "scripted";

                public IChatClient Create(LlmOptions options) => new NoModel();

                private sealed class NoModel : IChatClient
                {
                    public Task<ChatResponse> GetResponseAsync(IEnumerable<ChatMessage> messages,
                        ChatOptions? options = null, CancellationToken cancellationToken = default) =>
                        throw new InvalidOperationException("The model was called in a replay.");

                    public IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(
                        IEnumerable<ChatMessage> messages, ChatOptions? options = null,
                        CancellationToken cancellationToken = default) =>
                        throw new InvalidOperationException("The model was called in a replay.");

                    public object? GetService(Type serviceType, object? serviceKey = null) => null;

                    public void Dispose()
                    {
                    }
                }
            }
            """,
        ["NightEvalTests.cs"] = """
            using System.Net;
            using System.Net.Http.Json;
            using LouisAgent.Api.Evals.Hosting;
            using LouisAgent.Api.Evals.Testing;
            using LouisAgent.Api.Hosting;
            using LouisAgent.Core.Hosting;
            using LouisAgent.Core.Hosting.Builder;
            using LouisAgent.Evals.Contracts.Api;
            using LouisAgent.Evals.Contracts.Runs;
            using LouisAgent.Evals.Contracts.Runs.Json;
            using LouisAgent.SessionStream.Wire.Requests;
            using LouisAgent.Testing.Audit;
            using Microsoft.AspNetCore.Builder;
            using Microsoft.AspNetCore.Hosting;
            using Microsoft.Extensions.Configuration;
            using NUnit.Framework;

            namespace Night.Tests;

            public class NightEvalTests
            {
                // A live run through the routes on the scripted model, recorded to disk; then its replay through them.
                [Test]
                public async Task RecordsALiveRun_AndReplaysItThroughTheRoutes()
                {
                    Night.RecordedInThisProcess = true;
                    await using var app = await StartAsync();
                    using var http = Client(app);

                    var live = await RunAsync(http, RunKind.Live);
                    Assert.That(live.Status, Is.EqualTo(RunStatus.Finished), live.StoppedBecause);
                    Assert.That(live.Conversations.Select(conversation => conversation.Id),
                        Is.EqualTo([Night.Conversation]));
                    Assert.That(Facts(live), Does.Contain(("used Look", true)));
                    Assert.That(Calls(live), Is.EqualTo([("Look", false)]), "its own tool ran, and didn't fail");
                    Assert.That(FilesIn(Night.Recordings), Is.Not.Empty, "the live run's recordings are on disk");

                    var replay = await RunAsync(http, RunKind.Replay);
                    Assert.That((replay.Status, replay.Kind, replay.ReplayOf),
                        Is.EqualTo((RunStatus.Finished, RunKind.Replay, live.Id)), replay.StoppedBecause);
                    Assert.That(Facts(replay), Is.EqualTo(Facts(live)));

                    // The voice reaches its toolset with the door shut, so a session of the night agent still needs
                    // the key; with it, the route is there and lets it in.
                    using var unkeyed = new HttpClient { BaseAddress = http.BaseAddress };
                    using var refused = await OpenSessionAsync(unkeyed);
                    Assert.That(refused.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized),
                        "a session of the night agent opens without the key, so the door is open");
                    using var opened = await OpenSessionAsync(http);
                    Assert.That(opened.StatusCode,
                        Is.Not.EqualTo(HttpStatusCode.Unauthorized).And.Not.EqualTo(HttpStatusCode.NotFound),
                        await opened.Content.ReadAsStringAsync());
                    await app.StopAsync();
                }

                // The recording on disk replayed in a process of its own, on a model that fails if it is called.
                [Test]
                public async Task ReplaysTheRecordingOnDisk_WithNoModel()
                {
                    Assert.That(Night.RecordedInThisProcess, Is.False,
                        "the replay shares the recording's process, so it could pass from what that process holds");
                    var noModel = new HostServices(Providers: [new NoModelProvider()]);

                    var replayed = await EvalReplay.AssertFactsMetAsync(Night.Catalogue, noModel, Night.Settings(),
                        Night.Eval, Night.Recordings);

                    Assert.That(replayed, Is.EqualTo([Night.Conversation]));
                }

                // Built without its eval file, the host still starts, and a start of the eval is not found and records
                // nothing.
                [Test]
                public async Task WithoutItsEvalFile_AStartIsNotFound_AndRecordsNothing()
                {
                    await using var app = await StartAsync();
                    using var http = Client(app);

                    using var started = await StartAsync(http, RunKind.Live);

                    Assert.That(started.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
                    Assert.That(FilesIn(Night.Recordings).Concat(FilesIn(Night.Data)), Is.Empty);
                    await app.StopAsync();
                }

                // The product's API with its evals, on a free loopback port, recording into the project's own folders.
                private static async Task<WebApplication> StartAsync()
                {
                    var builder = WebApplication.CreateBuilder(new WebApplicationOptions
                    {
                        ContentRootPath = AppContext.BaseDirectory
                    });
                    builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
                    {
                        ["Agent:ReplayDirectory"] = Night.Recordings,
                        ["Evals:DataFolder"] = Night.Data,
                        ["Api:ApiKey"] = Night.Key
                    });
                    builder.WebHost.UseUrls("http://127.0.0.1:0");
                    builder.AddLouisAgent(agent => agent.Provider(new ScriptedProvider()).Audit(new InMemoryAuditSink())
                        .Api().Evals().AddPack<NightPack>().AddIdentity<NightIdentity>());
                    var app = builder.Build();
                    app.UseLouisAgent();
                    await app.StartAsync();
                    return app;
                }

                private static HttpClient Client(WebApplication app)
                {
                    var http = new HttpClient { BaseAddress = new Uri(app.Urls.Single()) };
                    http.DefaultRequestHeaders.Add("x-api-key", Night.Key);
                    return http;
                }

                private static Task<HttpResponseMessage> StartAsync(HttpClient http, RunKind kind) =>
                    http.PostAsJsonAsync($"/v1/admin/evals/{Night.Eval}/runs", new StartRunRequest(kind, 1),
                        RunJson.Options);

                // A session of the night agent asked for, as a client of the sessions API sends it.
                private static Task<HttpResponseMessage> OpenSessionAsync(HttpClient http)
                {
                    var nightSession = new CreateSessionRequest(Task: null, Run: null, Service: null,
                        Identity: Night.Eval);
                    return http.PostAsJsonAsync("/v1/sessions", nightSession);
                }

                // A run started through the routes and read until it has ended.
                private static async Task<EvalRun> RunAsync(HttpClient http, RunKind kind)
                {
                    using var started = await StartAsync(http, kind);
                    Assert.That(started.StatusCode, Is.EqualTo(HttpStatusCode.Accepted),
                        await started.Content.ReadAsStringAsync());
                    for (int tries = 0; tries < 600; tries++)
                    {
                        var run = (await http.GetFromJsonAsync<EvalRun>(started.Headers.Location, RunJson.Options))!;
                        if (run.Status != RunStatus.Running) return run;
                        await Task.Delay(100);
                    }

                    throw new TimeoutException($"The run at {started.Headers.Location} never ended.");
                }

                private static List<(string, bool)> Facts(EvalRun run) =>
                    [.. Turns(run).SelectMany(turn => turn.Facts).Select(mark => (mark.Text, mark.Met))];

                private static List<(string, bool)> Calls(EvalRun run) =>
                    [.. Turns(run).SelectMany(turn => turn.Transcript.Calls).Select(call => (call.Tool, call.Failed))];

                private static IEnumerable<TurnRun> Turns(EvalRun run) => run.Conversations
                    .SelectMany(conversation => conversation.Repeats).SelectMany(repeat => repeat.Turns);

                private static IEnumerable<string> FilesIn(string folder) =>
                    Directory.Exists(folder) ? Directory.EnumerateFiles(folder, "*", SearchOption.AllDirectories) : [];
            }
            """
    };
}
