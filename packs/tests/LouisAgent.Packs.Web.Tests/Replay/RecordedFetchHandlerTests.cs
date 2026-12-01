using System.Net;
using LouisAgent.Core.Config.Limits;
using LouisAgent.Core.Sessions.Replay;
using LouisAgent.Core.Web;
using LouisAgent.Core.Web.Fetching;
using LouisAgent.Packs.Web.Quotes;
using LouisAgent.Core.Web.Replay;
using static LouisAgent.Packs.Web.Tests.FakeWeb;

namespace LouisAgent.Packs.Web.Tests.Replay;

/// <summary>
/// The web pack's tools over a fetch recorded and replayed at the HttpClient's handler, outside the SSRF guard: a
/// replay gives the same tool text with no network and no DNS, a failure or a refused address is never recorded, and
/// no header reaches the folder.
/// </summary>
public class RecordedFetchHandlerTests
{
    /// <summary>The page the tests fetch.</summary>
    private const string Page = "https://example.com/guide";

    /// <summary>This turn's replay, recording or replaying the trial named, for the length of a block.</summary>
    private static IDisposable Using(WebReplayMode mode, string? of) =>
        SessionReplay.Use(new SessionReplay(mode, of, Model: false));

    /// <summary>A DNS that fails the test if it is asked anything.</summary>
    private static Task<System.Net.IPAddress[]> NoDns(string host, CancellationToken _) =>
        throw new InvalidOperationException("DNS must not be used");

    /// <summary>A network that fails the test if it is asked anything.</summary>
    private static HttpResponseMessage NoNetwork(HttpRequestMessage _) =>
        throw new InvalidOperationException("the network must not be used");

    /// <summary>The web tools on this stub, keeping their recordings in the folder, with today's web limits.</summary>
    private static WebTools ToolsOn(StubHandler stub, ReplayFolder folder,
        Func<string, CancellationToken, Task<System.Net.IPAddress[]>>? dns = null) =>
        new(new FakeSearch(), new PageFetcher(new WebLimits(), stub, dns ?? PublicDns, folder.Store), renderer: null);

    /// <summary>
    /// The call's text recorded on a web that answers as told, then replayed with no network and no DNS, which the
    /// replay must not use.
    /// </summary>
    private static async Task<(string Recorded, string Replayed)> RecordThenReplayAsync(
        Func<HttpRequestMessage, HttpResponseMessage> respond, ReplayFolder folder,
        Func<WebTools, Task<string>> call)
    {
        string recorded, replayed;
        using (Using(WebReplayMode.Record, "t")) recorded = await call(ToolsOn(new StubHandler(respond), folder));
        var dead = new StubHandler(NoNetwork);
        using (Using(WebReplayMode.Replay, "t")) replayed = await call(ToolsOn(dead, folder, NoDns));
        Assert.That(dead.Requests, Is.Empty, "a replay must not use the network");
        return (recorded, replayed);
    }

    /// <summary>An HTML page replays to the same tool text, with no network and no DNS.</summary>
    [Test]
    public async Task RecordingThenReplayingAnHtmlPage_WithNoNetworkAndNoDns_GivesTheSameToolText()
    {
        using var folder = new ReplayFolder();

        var (recorded, replayed) = await RecordThenReplayAsync(_ => Html(ArticleHtml), folder, t => t.FetchUrl(Page));

        Assert.That(recorded, Does.Contain("Install").And.Contain("untrusted web content"));
        Assert.That(replayed, Is.EqualTo(recorded));
    }

    /// <summary>A PDF replays to the same tool text.</summary>
    [Test]
    public async Task RecordingThenReplayingAPdf_GivesTheSameToolText()
    {
        using var folder = new ReplayFolder();
        byte[] pdf = PdfFixture.Of("Jaarverslag 2026");

        var (recorded, replayed) = await RecordThenReplayAsync(
            _ => new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new ByteArrayContent(pdf) { Headers = { ContentType = new("application/pdf") } }
            },
            folder, t => t.FetchUrl("https://example.com/verslag.pdf"));

        Assert.That(recorded, Does.Contain("Jaarverslag 2026"));
        Assert.That(replayed, Is.EqualTo(recorded));
    }

    /// <summary>
    /// A redirect replays to the same text and final address, each hop recorded as its own request.
    /// </summary>
    [Test]
    public async Task ARedirect_ReplaysToTheSameTextAndFinalAddress_WithOneIndexLinePerHop()
    {
        using var folder = new ReplayFolder();

        HttpResponseMessage Respond(HttpRequestMessage request) => request.RequestUri!.AbsolutePath == "/old"
            ? new HttpResponseMessage(HttpStatusCode.Found)
            {
                Headers = { Location = new Uri("https://example.com/new") }
            }
            : Html(ArticleHtml);

        var (recorded, replayed) =
            await RecordThenReplayAsync(Respond, folder, t => t.FetchUrl("https://example.com/old"));

        Assert.That(recorded, Does.Contain("https://example.com/new"));
        Assert.That(replayed, Is.EqualTo(recorded));
        Assert.That(File.ReadAllLines(folder.Trials.Single()), Has.Length.EqualTo(2));
    }

    /// <summary>An HTTP error is an answer too, and replays as the same text.</summary>
    [Test]
    public async Task AnHttpErrorStatus_ReplaysAsTheSameText()
    {
        using var folder = new ReplayFolder();

        var (recorded, replayed) = await RecordThenReplayAsync(
            _ => new HttpResponseMessage(HttpStatusCode.NotFound) { ReasonPhrase = "Not Found" }, folder,
            t => t.FetchUrl(Page));

        Assert.That(recorded, Does.Contain("HTTP 404"));
        Assert.That(replayed, Is.EqualTo(recorded));
    }

    /// <summary>A quote's check replays to the same text, with no network.</summary>
    [Test]
    public async Task VerifyQuote_RecordedAndReplayed_GivesTheSameText()
    {
        using var folder = new ReplayFolder();

        QuoteTools Quote(StubHandler stub, Func<string, CancellationToken, Task<System.Net.IPAddress[]>> dns) =>
            new(new PageFetcher(new WebLimits(), stub, dns, folder.Store));

        string recorded, replayed;
        using (Using(WebReplayMode.Record, "t"))
            recorded = await Quote(new StubHandler(_ => Html("<p>Eggs R34.99</p>")), PublicDns)
                .VerifyQuote(Page, "R34.99", "Eggs");
        var dead = new StubHandler(NoNetwork);
        using (Using(WebReplayMode.Replay, "t"))
            replayed = await Quote(dead, NoDns).VerifyQuote(Page, "R34.99", "Eggs");

        Assert.That(recorded, Does.StartWith("Found"));
        Assert.That(replayed, Is.EqualTo(recorded));
        Assert.That(dead.Requests, Is.Empty);
    }

    /// <summary>
    /// A recording whose DNS answers a private address is refused as it would be without a store, and saves nothing.
    /// </summary>
    [Test]
    public async Task ARecordingWhoseDnsAnswersAPrivateAddress_IsRefusedAsWithoutAStore_AndSavesNothing()
    {
        using var folder = new ReplayFolder();

        Task<System.Net.IPAddress[]> Private(string host, CancellationToken _) =>
            Task.FromResult(new[] { System.Net.IPAddress.Parse("10.0.0.5") });

        var stub = new StubHandler(_ => Html("secret"));
        string withoutStore = await new WebTools(new FakeSearch(),
                new PageFetcher(new WebLimits(), new StubHandler(_ => Html("secret")), Private), renderer: null)
            .FetchUrl(Page);

        string recording;
        using (Using(WebReplayMode.Record, "t")) recording = await ToolsOn(stub, folder, Private).FetchUrl(Page);

        Assert.That(recording, Is.EqualTo(withoutStore));
        Assert.That(stub.Requests, Is.Empty);
        Assert.That(folder.Entries, Is.Empty);
    }

    /// <summary>
    /// With no trial the handler passes the request through, the guard still checks, and the folder stays empty.
    /// </summary>
    [Test]
    public async Task WithNoTrial_ItPassesThrough_TheGuardStillChecks_AndTheFolderStaysEmpty()
    {
        using var folder = new ReplayFolder();
        var stub = new StubHandler(_ => Html(ArticleHtml));
        string text = await ToolsOn(stub, folder).FetchUrl(Page);

        Task<System.Net.IPAddress[]> Private(string host, CancellationToken _) =>
            Task.FromResult(new[] { System.Net.IPAddress.Parse("10.0.0.5") });

        var refused = new StubHandler(_ => Html("secret"));

        string blocked = await ToolsOn(refused, folder, Private).FetchUrl(Page);

        Assert.That(text, Does.Contain("Install"));
        Assert.That(blocked, Does.Contain("Error"));
        Assert.That(refused.Requests, Is.Empty);
        Assert.That(folder.Entries, Is.Empty);
    }

    /// <summary>No header of the request or the response reaches the folder: cookies and keys stay out.</summary>
    [Test]
    public async Task TheScrub_NoHeaderOfTheRequestOrTheResponse_ReachesTheFolder()
    {
        using var folder = new ReplayFolder();
        var response = Html("<p>hello</p>");
        response.Headers.TryAddWithoutValidation("Set-Cookie", "session=SECRET-COOKIE");
        response.Headers.TryAddWithoutValidation("X-Api-Key", "SECRET-KEY");
        using var invoker = new HttpMessageInvoker(new RecordedFetchHandler(folder.Store, new WebLimits())
        {
            InnerHandler = new StubHandler(_ => response)
        });
        var request = new HttpRequestMessage(HttpMethod.Get, Page);
        request.Headers.TryAddWithoutValidation("Authorization", "Bearer SECRET-TOKEN");

        using (Using(WebReplayMode.Record, "t")) (await invoker.SendAsync(request, CancellationToken.None)).Dispose();

        string[] files = Directory.GetFiles(folder.Path, "*", SearchOption.AllDirectories);
        Assert.That(files, Is.Not.Empty);
        Assert.That(files.Select(File.ReadAllText), Has.None.Contain("SECRET"));
    }

    /// <summary>A body over today's page size gives the too-large text, and nothing is saved.</summary>
    [Test]
    public async Task ABodyOverTheLimit_GivesTheTooLargeText_AndSavesNothing()
    {
        using var folder = new ReplayFolder();
        var big = new byte[6 * 1024 * 1024];

        string text;
        using (Using(WebReplayMode.Record, "t"))
            text = await ToolsOn(
                new StubHandler(_ => new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new ByteArrayContent(big)
                }), folder).FetchUrl(Page);

        Assert.That(text, Does.Contain("larger than 5 MB"));
        Assert.That(folder.Entries, Is.Empty);
    }

    /// <summary>A failure is not recorded, so its replay is a miss.</summary>
    [Test]
    public async Task AFailure_IsNotRecorded_SoItsReplayIsAMiss()
    {
        using var folder = new ReplayFolder();
        string recorded;
        using (Using(WebReplayMode.Record, "t"))
            recorded = await ToolsOn(new StubHandler(_ => throw new HttpRequestException("connection reset")), folder)
                .FetchUrl(Page);
        Assert.That(recorded, Does.Contain("connection reset"));
        Assert.That(folder.Entries, Is.Empty);

        string replayed;
        using (Using(WebReplayMode.Replay, "t"))
            replayed = await ToolsOn(new StubHandler(NoNetwork), folder, NoDns).FetchUrl(Page);
        Assert.That(replayed, Does.Contain("was not read in the recorded run"));
    }

    /// <summary>
    /// A miss says the page was not read in the recorded run, with its address, and never asks the web.
    /// </summary>
    [Test]
    public async Task AMiss_CarriesTheReplayMissText_AndTheStubIsNeverCalled()
    {
        using var folder = new ReplayFolder();
        var stub = new StubHandler(_ => Html(ArticleHtml));

        string text;
        using (Using(WebReplayMode.Replay, "t")) text = await ToolsOn(stub, folder, NoDns).FetchUrl(Page);

        Assert.That(text, Does.Contain(Page).And.Contain("was not read in the recorded run"));
        Assert.That(stub.Requests, Is.Empty);
        Assert.That(folder.Entries, Is.Empty);
    }

    /// <summary>
    /// A miss on an address with "buffer" in it is a miss, not the too-large text: the fetch tool tells them apart by
    /// the failure's kind, never by its words.
    /// </summary>
    [Test]
    public async Task AMissOnAnAddressWithBufferInIt_IsAMiss_NotTheTooLargeText()
    {
        using var folder = new ReplayFolder();

        string text;
        using (Using(WebReplayMode.Replay, "t"))
            text = await ToolsOn(new StubHandler(NoNetwork), folder, NoDns)
                .FetchUrl("https://en.wikipedia.org/wiki/Buffer_overflow");

        Assert.That(text, Does.Contain("was not read in the recorded run").And.Not.Contain("larger than"));
    }

    /// <summary>A failure whose text says "buffer" is still a fetch failure, not the too-large text.</summary>
    [Test]
    public async Task AFailureWhoseTextSaysBuffer_IsStillAFetchFailure_NotTheTooLargeText()
    {
        using var folder = new ReplayFolder();

        string text =
            await ToolsOn(new StubHandler(_ => throw new HttpRequestException("the buffer pool is exhausted")), folder)
                .FetchUrl(Page);

        Assert.That(text, Does.Contain("buffer pool").And.Not.Contain("larger than"));
    }

    /// <summary>
    /// The address check is skipped only when the fetcher has a store and the turn is a replay: a fetcher with no store
    /// resolves the address as always.
    /// </summary>
    [Test]
    public async Task AReplayWithNoStore_StillChecksTheAddress()
    {
        var resolved = new List<string>();

        Task<System.Net.IPAddress[]> Dns(string host, CancellationToken _)
        {
            resolved.Add(host);
            return PublicDns(host, _);
        }

        var tools = new WebTools(new FakeSearch(),
            new PageFetcher(new WebLimits(), new StubHandler(_ => Html(ArticleHtml)), Dns), renderer: null);

        using (Using(WebReplayMode.Replay, "t")) await tools.FetchUrl(Page);

        Assert.That(resolved, Is.EqualTo(new[] { "example.com" }));
    }
}
