using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using LouisAgent.Evals.Contracts.Grading;
using LouisAgent.Evals.Contracts.Runs;
using LouisAgent.Evals.Contracts.Runs.Json;
using LouisAgent.Evals.Contracts.Runs.Models;
using LouisAgent.Evals.Contracts.Transcripts;
using LouisAgent.Web.Evals.Public.Runs;

namespace LouisAgent.Web.Evals.Public.Tests.Runs;

/// <summary>
/// The public page reads the run published with the site, and its note, from the site's own address, as strictly as
/// every reader of a run; a site with no published file has none.
/// </summary>
public class PublishedRunTests
{
    private static readonly DateTimeOffset Started = new(2026, 11, 23, 6, 36, 33, TimeSpan.Zero);

    /// <summary>The run is read from the site's evals folder, whole, as it was published.</summary>
    [Test]
    public async Task TheRun_IsReadFromTheSitesEvalsFolder_Whole()
    {
        var run = Run();
        var (published, stub) = Published(_ => Json(run));

        var found = await published.FindRunAsync();

        Assert.That(stub.Requests.Single().Url, Is.EqualTo("http://localhost/evals/guide.json"));
        Assert.That(JsonSerializer.Serialize(found, RunJson.Options),
            Is.EqualTo(JsonSerializer.Serialize(run, RunJson.Options)));
    }

    /// <summary>The note is read from beside the run.</summary>
    [Test]
    public async Task TheNote_IsReadFromBesideTheRun()
    {
        var note = new PublishedRunNote("aa5e1bcc4", "Two misses the judge explains well.");
        var (published, stub) = Published(_ => Json(note));

        var found = await published.FindNoteAsync();

        Assert.That(stub.Requests.Single().Url, Is.EqualTo("http://localhost/evals/guide.note.json"));
        Assert.That(found, Is.EqualTo(note));
    }

    /// <summary>A site that publishes no run, or no note, has none, not an exception.</summary>
    [Test]
    public async Task AMissingFile_IsNone()
    {
        var (published, _) = Published(_ => new HttpResponseMessage(HttpStatusCode.NotFound));

        Assert.That(await published.FindRunAsync(), Is.Null);
        Assert.That(await published.FindNoteAsync(), Is.Null);
    }

    /// <summary>A file that isn't a run, one field too many, is refused, never half-read.</summary>
    [Test]
    public void AFileThatIsntARun_IsRefused()
    {
        string run = JsonSerializer.Serialize(Run(), RunJson.Options);
        string withMore = $$"""{"secret":"x",{{run.TrimStart()[1..]}}""";
        var (published, _) = Published(_ => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(withMore, Encoding.UTF8, "application/json")
        });

        Assert.ThrowsAsync<JsonException>(published.FindRunAsync);
    }

    /// <summary>A site whose files can't be reached says so, rather than showing no run.</summary>
    [Test]
    public void AnUnreachableSite_Throws()
    {
        var (published, _) = Published(_ => new HttpResponseMessage(HttpStatusCode.InternalServerError));

        Assert.ThrowsAsync<HttpRequestException>(published.FindRunAsync);
    }

    /// <summary>A client with no address, the server's own, has nowhere to ask, so it asks nothing.</summary>
    [Test]
    public async Task AClientWithNoAddress_AsksNothing()
    {
        var stub = new StubHandler(_ => Json(Run()));
        var published = new PublishedRun(new HttpClient(stub), "guide");

        Assert.That(await published.FindRunAsync(), Is.Null);
        Assert.That(stub.Requests, Is.Empty);
    }

    /// <summary>The guide's published run, read over a stub of the site.</summary>
    private static (PublishedRun Published, StubHandler Stub) Published(
        Func<HttpRequestMessage, HttpResponseMessage> answer)
    {
        var stub = new StubHandler(answer);
        var http = new HttpClient(stub) { BaseAddress = new Uri("http://localhost/") };
        return (new PublishedRun(http, "guide"), stub);
    }

    /// <summary>An answer of this value, written as a run is written.</summary>
    private static HttpResponseMessage Json<T>(T value) =>
        new(HttpStatusCode.OK) { Content = JsonContent.Create(value, options: RunJson.Options) };

    /// <summary>A finished run with a flipped mark.</summary>
    private static EvalRun Run()
    {
        var model = new ResolvedModel("anthropic", "claude-haiku-5-5", "low");
        var transcript = new TurnTranscript("What is it?", "A framework.", [], TimeSpan.FromSeconds(6));
        var flipped = new Mark("Names the doc", false, "It doesn't.") { Flip = new Flip(Started) };
        var turn = new TurnRun(transcript, [new Mark("no-error", true, "No error.")], [flipped], null, null);
        return new EvalRun("20261123-063633-guide", "guide", "louis-agent-guide", model, model, RunKind.Live, 1,
            Started, [new ConversationRun("guide-what-is", 1, [new RepeatRun(1, [turn])])])
        {
            Status = RunStatus.Finished,
            EndedAt = Started.AddSeconds(33)
        };
    }
}
