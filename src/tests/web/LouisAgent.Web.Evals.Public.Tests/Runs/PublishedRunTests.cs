using System.Diagnostics;
using System.Net;
using System.Text.Json;
using LouisAgent.Evals.Contracts.Grading;
using LouisAgent.Evals.Contracts.Runs;
using LouisAgent.Evals.Contracts.Runs.Json;
using LouisAgent.Evals.Contracts.Runs.Models;
using LouisAgent.Evals.Contracts.Transcripts;
using LouisAgent.Web.Evals.Public.Runs;

namespace LouisAgent.Web.Evals.Public.Tests.Runs;

/// <summary>
/// The public page reads the run published with the site, and its note, from the site's own files, as strictly as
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
        var files = Files(("evals/guide.json", JsonSerializer.Serialize(run, RunJson.Options)));

        var found = await new PublishedRun(files, "guide").FindRunAsync();

        Assert.That(files.Asked, Is.EqualTo(new[] { "evals/guide.json" }));
        Assert.That(JsonSerializer.Serialize(found, RunJson.Options),
            Is.EqualTo(JsonSerializer.Serialize(run, RunJson.Options)));
    }

    /// <summary>The note is read from beside the run.</summary>
    [Test]
    public async Task TheNote_IsReadFromBesideTheRun()
    {
        var note = new PublishedRunNote("aa5e1bcc4", "Two misses the judge explains well.");
        var files = Files(("evals/guide.note.json", JsonSerializer.Serialize(note, RunJson.Options)));

        var found = await new PublishedRun(files, "guide").FindNoteAsync();

        Assert.That(files.Asked, Is.EqualTo(new[] { "evals/guide.note.json" }));
        Assert.That(found, Is.EqualTo(note));
    }

    /// <summary>The run's file is asked for by its own name under the web root, never an escaped address.</summary>
    [Test]
    public async Task TheRunsFile_IsAskedForByItsOwnName()
    {
        var files = Files();

        await new PublishedRun(files, "the guide").FindRunAsync();

        Assert.That(files.Asked, Is.EqualTo(new[] { "evals/the guide.json" }));
    }

    /// <summary>A site that publishes no run, or no note, has none, not an exception.</summary>
    [Test]
    public async Task AMissingFile_IsNone()
    {
        var published = new PublishedRun(Files(), "guide");

        Assert.That(await published.FindRunAsync(), Is.Null);
        Assert.That(await published.FindNoteAsync(), Is.Null);
    }

    /// <summary>A file that isn't a run, one field too many, is refused, never half-read.</summary>
    [Test]
    public void AFileThatIsntARun_IsRefused()
    {
        string run = JsonSerializer.Serialize(Run(), RunJson.Options);
        string withMore = $$"""{"secret":"x",{{run.TrimStart()[1..]}}""";
        var published = new PublishedRun(Files(("evals/guide.json", withMore)), "guide");

        var thrown = Assert.ThrowsAsync<JsonException>(published.FindRunAsync);
        Assert.That(thrown!.Message, Does.Contain("secret"));
    }

    /// <summary>A page's read finds the run and the note beside it, each whole.</summary>
    [Test]
    public async Task ARead_FindsTheRunAndItsNote()
    {
        var run = Run();
        var note = new PublishedRunNote("aa5e1bcc4", "Two misses the judge explains well.");
        var files = Files(("evals/guide.json", JsonSerializer.Serialize(run, RunJson.Options)),
            ("evals/guide.note.json", JsonSerializer.Serialize(note, RunJson.Options)));

        var read = await new PublishedRun(files, "guide").ReadAsync();

        Assert.That(read.Outcome, Is.EqualTo(PublishedRunOutcome.Found));
        Assert.That(JsonSerializer.Serialize(read.Run, RunJson.Options),
            Is.EqualTo(JsonSerializer.Serialize(run, RunJson.Options)));
        Assert.That(read.Note, Is.EqualTo(note));
    }

    /// <summary>A site with no run's file publishes none, and no note is asked for.</summary>
    [Test]
    public async Task ARead_WithNoFile_IsNonePublished()
    {
        var files = Files();

        var read = await new PublishedRun(files, "guide").ReadAsync();

        Assert.That(read.Outcome, Is.EqualTo(PublishedRunOutcome.NonePublished));
        Assert.That(read.Run, Is.Null);
        Assert.That(files.Asked, Is.EqualTo(new[] { "evals/guide.json" }));
    }

    /// <summary>A site that fails when asked is unreadable, never a site that publishes none.</summary>
    [Test]
    public async Task ARead_OfAFailingSite_IsUnreadable()
    {
        var http = new HttpClient(new StubHandler(_ => new HttpResponseMessage(HttpStatusCode.InternalServerError)))
        {
            BaseAddress = new Uri("http://localhost/")
        };

        var read = await new PublishedRun(new SiteFilesOverHttp(http), "guide").ReadAsync();

        Assert.That(read.Outcome, Is.EqualTo(PublishedRunOutcome.Unreadable));
        Assert.That(read.Run, Is.Null);
    }

    /// <summary>A file that isn't a run is unreadable, never half-read.</summary>
    [Test]
    public async Task ARead_OfAFileThatIsntARun_IsUnreadable()
    {
        var files = Files(("evals/guide.json", """{"secret":"x"}"""));

        var read = await new PublishedRun(files, "guide").ReadAsync();

        Assert.That(read.Outcome, Is.EqualTo(PublishedRunOutcome.Unreadable));
        Assert.That(read.Run, Is.Null);
    }

    /// <summary>A file the site can't open, or isn't allowed to, is unreadable, never a crash of the page.</summary>
    [Test]
    public async Task ARead_OfAFileTheSiteCantOpen_IsUnreadable()
    {
        Exception[] failures = [new IOException("The disk failed."), new UnauthorizedAccessException("No access.")];

        foreach (var failure in failures)
        {
            var read = await new PublishedRun(new SiteFilesThatThrow(failure), "guide").ReadAsync();

            Assert.That(read.Outcome, Is.EqualTo(PublishedRunOutcome.Unreadable), failure.GetType().Name);
            Assert.That(read.Run, Is.Null);
        }
    }

    /// <summary>A site that takes longer than its client waits is unreadable.</summary>
    [Test]
    public async Task ARead_OfASiteThatTakesTooLong_IsUnreadable()
    {
        var http = new HttpClient(new NeverAnswers())
        {
            BaseAddress = new Uri("http://localhost/"),
            Timeout = TimeSpan.FromMilliseconds(50)
        };

        var read = await new PublishedRun(new SiteFilesOverHttp(http), "guide").ReadAsync();

        Assert.That(read.Outcome, Is.EqualTo(PublishedRunOutcome.Unreadable));
        Assert.That(read.Run, Is.Null);
    }

    /// <summary>A read the caller called off is the caller's, and comes through, never as a failing site.</summary>
    [Test]
    public void ARead_TheCallerCalledOff_Throws()
    {
        var published = new PublishedRun(new SiteFilesThatThrow(new OperationCanceledException()), "guide");

        Assert.ThrowsAsync<OperationCanceledException>(published.ReadAsync);
    }

    /// <summary>The site's files, holding these paths and their text.</summary>
    private static SiteFilesFake Files(params (string Path, string Text)[] files) =>
        new(files.ToDictionary(file => file.Path, file => file.Text));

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

    /// <summary>A site that never answers, so only the client's own wait ends the request.</summary>
    private sealed class NeverAnswers : HttpMessageHandler
    {
        /// <inheritdoc />
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            await Task.Delay(Timeout.Infinite, cancellationToken);
            throw new UnreachableException();
        }
    }
}
