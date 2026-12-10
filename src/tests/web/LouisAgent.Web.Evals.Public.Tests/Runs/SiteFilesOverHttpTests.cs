using System.Net;
using LouisAgent.Web.Evals.Public.Runs;

namespace LouisAgent.Web.Evals.Public.Tests.Runs;

/// <summary>
/// In the browser a page asks the site's own address for its files: a file there reads back, one the site hasn't is
/// none, a site that fails says so, and a client with nowhere to ask asks nothing.
/// </summary>
public class SiteFilesOverHttpTests
{
    /// <summary>A file the site serves reads back from its own address.</summary>
    [Test]
    public async Task AFileTheSiteServes_ReadsBack()
    {
        var (files, stub) = Files(_ =>
            new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("a run") });

        await using var stream = await files.OpenReadAsync("evals/guide.json");

        Assert.That(stub.Requests.Single().Url, Is.EqualTo("http://localhost/evals/guide.json"));
        using var reader = new StreamReader(stream!);
        Assert.That(await reader.ReadToEndAsync(), Is.EqualTo("a run"));
    }

    /// <summary>
    /// A path is the file's own name under the web root, so each of its parts is escaped into the address it asks,
    /// a space and a hash too.
    /// </summary>
    [Test]
    public async Task APathsParts_AreEscapedIntoTheAddress()
    {
        Uri? asked = null;
        var (files, _) = Files(request =>
        {
            asked = request.RequestUri;
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("a run") };
        });

        await using var stream = await files.OpenReadAsync("evals/the guide #2.json");

        Assert.That(asked!.AbsoluteUri, Is.EqualTo("http://localhost/evals/the%20guide%20%232.json"));
    }

    /// <summary>A file the site doesn't have is none, not an exception.</summary>
    [Test]
    public async Task AMissingFile_IsNone()
    {
        var (files, _) = Files(_ => new HttpResponseMessage(HttpStatusCode.NotFound));

        Assert.That(await files.OpenReadAsync("evals/guide.json"), Is.Null);
    }

    /// <summary>A site that fails to answer says so, rather than seeming to have no file.</summary>
    [Test]
    public void ASiteThatFails_Throws()
    {
        var (files, _) = Files(_ => new HttpResponseMessage(HttpStatusCode.InternalServerError));

        var thrown = Assert.ThrowsAsync<HttpRequestException>(() => files.OpenReadAsync("evals/guide.json"));
        Assert.That(thrown!.StatusCode, Is.EqualTo(HttpStatusCode.InternalServerError));
    }

    /// <summary>A client with no address has nowhere to ask, so it asks nothing and has none.</summary>
    [Test]
    public async Task AClientWithNoAddress_AsksNothing()
    {
        var stub = new StubHandler(_ => new HttpResponseMessage(HttpStatusCode.OK));
        var files = new SiteFilesOverHttp(new HttpClient(stub));

        Assert.That(await files.OpenReadAsync("evals/guide.json"), Is.Null);
        Assert.That(stub.Requests, Is.Empty);
    }

    /// <summary>No client at all has none either.</summary>
    [Test]
    public async Task NoClient_IsNone() =>
        Assert.That(await new SiteFilesOverHttp(null).OpenReadAsync("evals/guide.json"), Is.Null);

    /// <summary>The site's files over a stub of the site at its own address.</summary>
    private static (SiteFilesOverHttp Files, StubHandler Stub) Files(
        Func<HttpRequestMessage, HttpResponseMessage> answer)
    {
        var stub = new StubHandler(answer);
        var http = new HttpClient(stub) { BaseAddress = new Uri("http://localhost/") };
        return (new SiteFilesOverHttp(http), stub);
    }
}
