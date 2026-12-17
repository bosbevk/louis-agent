using System.Net;
using System.Text;
using LouisAgent.Api.Config;
using LouisAgent.Api.Endpoints;
using LouisAgent.Choices;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.TestHost;

namespace LouisAgent.Api.Tests.Endpoints.Routing.Access;

/// <summary>
/// With its key off the API answers only this machine, so another site's web page can't use it through the browser of
/// the person who runs it. With a key nothing is asked of the host's name or the page.
/// </summary>
public class OnlyThisMachineTests
{
    /// <summary>The key the API takes where its key check is on.</summary>
    private const string ApiKey = "test-key";

    /// <summary>The words that tell this refusal from any other.</summary>
    private const string Reason = "answers only this machine";

    /// <summary>The address the API is reached at on this machine.</summary>
    private const string Local = "localhost:5101";

    /// <summary>What a browser says of a page on another site than the one it calls.</summary>
    private const string CrossSite = "cross-site";

    /// <summary>The file in the workspace, and what it says.</summary>
    private const string FileName = "notes.txt";

    private const string FileText = "only for this machine";

    private static readonly Call ReadTheFile = new(HttpMethods.Get, "/v1/workspace/file", $"?path={FileName}");

    private static readonly Call OpenAChat = new(HttpMethods.Post, "/v1/sessions") { Body = "{}" };

    private static readonly Call ReloadTheSkills = new(HttpMethods.Post, "/v1/skills/reload");

    private string _workspace = null!;

    /// <summary>A workspace with one file in it.</summary>
    [SetUp]
    public void SetUp()
    {
        _workspace = Directory.CreateTempSubdirectory("only-this-machine-").FullName;
        File.WriteAllText(Path.Combine(_workspace, FileName), FileText);
    }

    /// <summary>Removes the workspace.</summary>
    [TearDown]
    public void TearDown() => Directory.Delete(_workspace, recursive: true);

    /// <summary>The calls another site's page could make through a browser on this machine.</summary>
    private static IEnumerable<TestCaseData> ForeignCalls()
    {
        // The site pointed its own name at this machine. A browser sends no origin with a read of the page's own site.
        yield return new TestCaseData(ReadTheFile with { Host = "evil.example" }).SetArgDisplayNames("a file read");
        yield return new TestCaseData(OpenAChat with
        {
            Host = "evil.example:5101",
            Origin = "http://evil.example:5101"
        }).SetArgDisplayNames("a chat opened");
        yield return new TestCaseData(new Call(HttpMethods.Get, "/health") { Host = "evil.example" })
            .SetArgDisplayNames("a path outside the API's version");

        // The site calls this machine by its own address, from its page or from one the browser gives no name.
        yield return new TestCaseData(ReloadTheSkills with { Origin = "http://evil.example" })
            .SetArgDisplayNames("the skills reloaded");
        yield return new TestCaseData(ReloadTheSkills with { Origin = "null" })
            .SetArgDisplayNames("the skills reloaded by a page with no name");

        // The site only loads the address, which names no origin, so what the browser says of the site gives it away.
        yield return new TestCaseData(ReadTheFile with
        {
            FetchSites = [CrossSite],
            FetchMode = "no-cors",
            FetchDestination = "image"
        }).SetArgDisplayNames("a file loaded as an image");
        yield return new TestCaseData(ReadTheFile with
        {
            FetchSites = [CrossSite],
            FetchMode = "navigate",
            FetchDestination = "document"
        }).SetArgDisplayNames("a file opened in the main window");

        // No browser writes these, so the reading that refuses is taken.
        yield return new TestCaseData(ReadTheFile with { FetchSites = ["none", CrossSite] })
            .SetArgDisplayNames("a file read with the header twice");
        yield return new TestCaseData(ReadTheFile with { FetchSites = [$"same-origin, {CrossSite}"] })
            .SetArgDisplayNames("a file read with two values in one header");
        yield return new TestCaseData(ReadTheFile with { FetchSites = ["Cross-Site"] })
            .SetArgDisplayNames("a file read with the value in another case");
    }

    /// <summary>With the key off, each is refused in the API's error shape, saying why.</summary>
    [TestCaseSource(nameof(ForeignCalls))]
    public async Task WithTheKeyOff_AnotherSitesCall_IsRefused(Call call)
    {
        await using var app = ApiTestHost.Build(workspaceRoot: _workspace);
        var answer = await SendAsync(app, call);

        Assert.Multiple(() =>
        {
            Assert.That(answer.Status, Is.EqualTo(HttpStatusCode.Forbidden));
            Assert.That(answer.Body, Does.Contain(ApiErrorKind.Permission.Wire()));
            Assert.That(answer.Body, Does.Contain(Reason));
            Assert.That(answer.Body, Does.Not.Contain(FileText));
        });
    }

    /// <summary>With the key off, a caller on this machine that isn't a web page reads the file.</summary>
    [TestCase("localhost:5101")]
    [TestCase("127.0.0.1:5101")]
    [TestCase("[::1]:5101")]
    public async Task WithTheKeyOff_ACallToThisMachine_IsAnswered(string host)
    {
        await using var app = ApiTestHost.Build(workspaceRoot: _workspace);
        var answer = await SendAsync(app, ReadTheFile with { Host = host });

        Assert.That(answer.Status, Is.EqualTo(HttpStatusCode.OK), answer.Body);
        Assert.That(answer.Body, Does.Contain(FileText));
    }

    /// <summary>The calls a browser marks, or doesn't, that no other site's page is shown to have made.</summary>
    private static IEnumerable<TestCaseData> CallsNotShownToBeForeign()
    {
        yield return new TestCaseData(ReadTheFile).SetArgDisplayNames("a read with no header");
        yield return new TestCaseData(ReadTheFile with { FetchSites = ["none"] })
            .SetArgDisplayNames("an address a person typed");
        yield return new TestCaseData(ReadTheFile with { FetchSites = ["same-origin"] })
            .SetArgDisplayNames("a read by the API's own page");
        yield return new TestCaseData(ReadTheFile with { FetchSites = ["same-site"] })
            .SetArgDisplayNames("a read by a page on another port");
        yield return new TestCaseData(ReadTheFile with { FetchSites = ["somewhere-else"] })
            .SetArgDisplayNames("a read with an unknown value");

        // A page on localhost that calls 127.0.0.1 is another site to the browser, yet this machine served it.
        yield return new TestCaseData(ReadTheFile with
        {
            Origin = "http://localhost:3000",
            FetchSites = [CrossSite]
        }).SetArgDisplayNames("a read by a page this machine served under another name");
        yield return new TestCaseData(new Call(HttpMethods.Get, "/health") { FetchSites = [CrossSite] })
            .SetArgDisplayNames("a path outside the API's version");
    }

    /// <summary>With the key off, each is answered.</summary>
    [TestCaseSource(nameof(CallsNotShownToBeForeign))]
    public async Task WithTheKeyOff_ACallNotShownToBeForeign_IsAnswered(Call call)
    {
        await using var app = ApiTestHost.Build(workspaceRoot: _workspace);
        var answer = await SendAsync(app, call);

        Assert.That(answer.Status, Is.EqualTo(HttpStatusCode.OK), answer.Body);
    }

    /// <summary>
    /// With the key off, the API's own page opens a chat, and so does a page this machine serves on another port.
    /// </summary>
    [TestCase("http://localhost:5101")]
    [TestCase("http://127.0.0.1:3000")]
    public async Task WithTheKeyOff_APageOfThisMachine_OpensAChat(string origin)
    {
        await using var app = ApiTestHost.Build();
        var answer = await SendAsync(app, OpenAChat with { Origin = origin });

        Assert.That(answer.Status, Is.EqualTo(HttpStatusCode.Created), answer.Body);
    }

    /// <summary>With a key, a site's page opens a chat with the site's open agent, under the site's own name.</summary>
    [Test]
    public async Task WithAKey_ASitesOwnPage_OpensAChatThroughTheOpenDoor()
    {
        var guide = new FakeIdentity("guide", voice: TestAgent.OtherVoice);
        var door = new OpenDoorOptions
        {
            Identities = ["guide"],
            SessionsPerDay = 2
        };
        await using var app = ApiTestHost.Build(ApiKey, moreIdentities: [guide], openDoor: door);
        var answer = await SendAsync(app, OpenAChat with
        {
            Host = "louis-agent.dev",
            Origin = "https://louis-agent.dev",
            Body = """{"identity":"guide"}"""
        });

        Assert.That(answer.Status, Is.EqualTo(HttpStatusCode.Created), answer.Body);
    }

    /// <summary>With a key, another container reaches the API by its service's name.</summary>
    [Test]
    public async Task WithAKey_ACallByAnotherName_IsAnswered()
    {
        await using var app = ApiTestHost.Build(ApiKey, workspaceRoot: _workspace);
        var answer = await SendAsync(app, ReadTheFile with
        {
            Host = "api:8080",
            Key = ApiKey
        });

        Assert.That(answer.Status, Is.EqualTo(HttpStatusCode.OK), answer.Body);
    }

    /// <summary>With a key, the key alone decides, wherever the browser says the call comes from.</summary>
    [Test]
    public async Task WithAKey_ACallFromAnotherSite_IsAnswered()
    {
        await using var app = ApiTestHost.Build(ApiKey, workspaceRoot: _workspace);
        var answer = await SendAsync(app, ReadTheFile with
        {
            FetchSites = [CrossSite],
            Key = ApiKey
        });

        Assert.That(answer.Status, Is.EqualTo(HttpStatusCode.OK), answer.Body);
    }

    /// <summary>Starts the API and sends it the call, as the server receives it.</summary>
    private static async Task<Answer> SendAsync(WebApplication app, Call call)
    {
        await app.StartAsync();
        var context = await app.GetTestServer().SendAsync(sent => call.WriteOn(sent.Request));
        using var body = new StreamReader(context.Response.Body);
        return new Answer((HttpStatusCode)context.Response.StatusCode, await body.ReadToEndAsync());
    }

    /// <summary>A call of the API: what it asks, the name it is made to, and the page and key it comes with.</summary>
    public sealed record Call(string Method, string Path, string Query = "")
    {
        /// <summary>The name the caller reached the API by, with its port.</summary>
        public string Host { get; init; } = Local;

        /// <summary>The site whose page made the call; none for a caller that isn't a web page.</summary>
        public string? Origin { get; init; }

        /// <summary>
        /// How far away the browser says the calling page is, a value for each time the header is sent.
        /// </summary>
        public string[] FetchSites { get; init; } = [];

        /// <summary>How the browser loads the address, if it says.</summary>
        public string? FetchMode { get; init; }

        /// <summary>What the browser loads the address for, if it says.</summary>
        public string? FetchDestination { get; init; }

        /// <summary>The key the caller brings, if it has one.</summary>
        public string? Key { get; init; }

        /// <summary>The JSON the call carries, if any.</summary>
        public string? Body { get; init; }

        /// <summary>Writes the call as the request the server receives.</summary>
        public void WriteOn(HttpRequest request)
        {
            request.Method = Method;
            request.Path = Path;
            request.QueryString = new QueryString(Query);
            request.Host = new HostString(Host);
            if (Origin is not null) request.Headers.Origin = Origin;
            if (FetchSites.Length > 0) request.Headers["Sec-Fetch-Site"] = FetchSites;
            if (FetchMode is not null) request.Headers["Sec-Fetch-Mode"] = FetchMode;
            if (FetchDestination is not null) request.Headers["Sec-Fetch-Dest"] = FetchDestination;
            if (Key is not null) request.Headers["x-api-key"] = Key;
            if (Body is null) return;

            byte[] body = Encoding.UTF8.GetBytes(Body);
            request.ContentType = "application/json";
            request.ContentLength = body.Length;
            request.Body = new MemoryStream(body);
        }
    }

    /// <summary>What the API answered: the status and the words.</summary>
    private sealed record Answer(HttpStatusCode Status, string Body);
}
