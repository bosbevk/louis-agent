using System.Net;
using System.Security.Claims;
using LouisAgent.Api.Contracts;
using LouisAgent.Api.Endpoints.Routing;
using LouisAgent.Choices;
using LouisAgent.Core.Sessions.Replay.Store;
using LouisAgent.SessionStream.Wire.Replies;
using LouisAgent.SessionStream.Wire.Requests;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.TestHost;

namespace LouisAgent.Api.Tests.Endpoints.Sessions;

/// <summary>
/// Opening a chat checks everything before it changes anything: an eval's trial recorded again is cleared only once its
/// chat has opened, so a retry refused for any reason leaves the first recording for a replay to meet.
/// </summary>
public class SessionHandlersTests
{
    private const string Key = "test-key";

    /// <summary>The header the test's own middleware reads the signed-in person from.</summary>
    private const string PersonHeader = "x-test-person";

    /// <summary>The eval's run and task, and the trial they record under.</summary>
    private const string Run = "run_1";

    private const string EvalTask = "bobotie";
    private const string Trial = $"{Run}/{EvalTask}";

    /// <summary>What the first attempt of the trial asked of the web.</summary>
    private static readonly ReplayAsk Asked = new(ReplayKind.Fetch, "https://example.com/");

    /// <summary>The folder the API keeps its recordings in, a fresh one for each test.</summary>
    private string _recordings = "";

    /// <summary>Makes the test's recordings folder.</summary>
    [SetUp]
    public void MakeTheFolder() => _recordings = Directory.CreateTempSubdirectory("refused-retry-").FullName;

    /// <summary>Removes the test's recordings folder.</summary>
    [TearDown]
    public void RemoveTheFolder() => Directory.Delete(_recordings, recursive: true);

    /// <summary>Why a retry of the recorded trial is refused.</summary>
    public enum Refusal
    {
        AParentThatIsntTheCallers,
        AVisitorsChatOnAnotherPair,
        AnUnknownPair,
        ADepthPastTheLimit,
        AnUnknownIdentity
    }

    /// <summary>
    /// A retry refused for its owner, its pair, its depth or its identity leaves the first attempt's recording as it
    /// was, so a replay of the trial still meets it.
    /// </summary>
    [TestCase(Refusal.AParentThatIsntTheCallers, HttpStatusCode.NotFound)]
    [TestCase(Refusal.AVisitorsChatOnAnotherPair, HttpStatusCode.BadRequest)]
    [TestCase(Refusal.AnUnknownPair, HttpStatusCode.BadRequest)]
    [TestCase(Refusal.ADepthPastTheLimit, HttpStatusCode.BadRequest)]
    [TestCase(Refusal.AnUnknownIdentity, HttpStatusCode.BadRequest)]
    public async Task ARefusedRetry_LeavesTheRecordingForAReplay(Refusal refusal, HttpStatusCode answer)
    {
        var recordings = await RecordedAsync();
        await using var app = await StartAsync();

        using var refused = await RetryAsync(app, refusal);

        Assert.That(refused.StatusCode, Is.EqualTo(answer), await refused.Content.ReadAsStringAsync());
        Assert.That(await recordings.FindAsync<string>(Trial, Asked), Is.Not.Null, "the first attempt's recording");
    }

    /// <summary>A retry that opens starts the trial afresh, so its replay sees the second attempt alone.</summary>
    [Test]
    public async Task ARetryThatOpens_StartsTheTrialAfresh()
    {
        var recordings = await RecordedAsync();
        await using var app = await StartAsync();

        using var opened = await SendAsync(app, Recording(), keyed: true);

        Assert.That(opened.StatusCode, Is.EqualTo(HttpStatusCode.Created), await opened.Content.ReadAsStringAsync());
        Assert.That(await recordings.FindAsync<string>(Trial, Asked), Is.Null, "the first attempt's recording");
    }

    /// <summary>Retries the recorded trial in a way that is refused for this reason.</summary>
    private static async Task<HttpResponseMessage> RetryAsync(WebApplication app, Refusal refusal) =>
        refusal switch
        {
            Refusal.AParentThatIsntTheCallers => await SendAsync(app,
                Recording() with
                {
                    Depth = 1,
                    Parent = await AnnsChatAsync(app)
                }, person: "bob"),
            Refusal.AVisitorsChatOnAnotherPair => await SendAsync(app,
                Recording() with
                {
                    Service = OpenDoor.LedgerService,
                    Model = "qwen",
                    Effort = "off"
                }, keyed: true),
            Refusal.AnUnknownPair => await SendAsync(app, Recording() with
            {
                Model = "gpt",
                Effort = "low"
            },
                keyed: true),
            Refusal.ADepthPastTheLimit => await SendAsync(app, Recording() with { Depth = 99 }, keyed: true),
            Refusal.AnUnknownIdentity => await SendAsync(app, Recording() with { Identity = "nobody" }, keyed: true),
            _ => throw new ArgumentOutOfRangeException(nameof(refusal), refusal, null)
        };

    /// <summary>The eval's opening that records its trial again.</summary>
    private static CreateSessionRequest Recording() =>
        new(EvalTask, Run, null, [TestToolset.Files.Wire()], Replay: new ReplayRequest("record", null));

    /// <summary>The first attempt's recording of the trial, in the folder the API keeps them in.</summary>
    private async Task<ReplayStore> RecordedAsync()
    {
        var recordings = new ReplayStore(_recordings);
        await recordings.SaveAnswerAsync(Trial, Asked, "the page as it was");
        return recordings;
    }

    /// <summary>A chat Ann opens, signed in, as the parent a chat names.</summary>
    private static async Task<string> AnnsChatAsync(WebApplication app)
    {
        var hers = new CreateSessionRequest(null, null, null, [TestToolset.Files.Wire()]);
        using var opened = await SendAsync(app, hers, person: "ann");
        var reply = await opened.Content.ReadFromJsonAsync<SessionCreatedReply>(SessionJson.SnakeCase);
        return $"{reply!.SessionId}#1";
    }

    /// <summary>
    /// The API behind the key on haiku at low with qwen at off beside it, people signed in, keeping its recordings in
    /// the test's folder.
    /// </summary>
    private async Task<WebApplication> StartAsync()
    {
        var app = ApiTestHost.Build(Key, llm: TestModels.HaikuAndQwen(), replayDirectory: _recordings,
            beforeTheGate: PlayThePerson);
        await app.StartAsync();
        return app;
    }

    /// <summary>Asks for a chat as the key or as a signed-in person.</summary>
    private static async Task<HttpResponseMessage> SendAsync(WebApplication app, CreateSessionRequest body,
        bool keyed = false, string? person = null)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, "/v1/sessions");
        request.Content = JsonContent.Create(body, options: SessionJson.SnakeCase);
        if (keyed) request.Headers.Add("x-api-key", Key);
        if (person is not null)
        {
            request.Headers.Add(PersonHeader, person);
            request.Headers.Add(ApiHeaders.RequestedWith, ApiHeaders.RequestedWithWeb);
        }

        return await app.GetTestClient().SendAsync(request);
    }

    /// <summary>Puts the person the request names in its header on it, as the accounts' cookie would.</summary>
    private static void PlayThePerson(IApplicationBuilder app) =>
        app.Use((context, next) =>
        {
            if (context.Request.Headers[PersonHeader].FirstOrDefault() is { } person)
                context.User = new ClaimsPrincipal(
                    new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, person)], "cookie"));
            return next(context);
        });
}
