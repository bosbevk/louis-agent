using System.Text.Json;
using LouisAgent.Api.Site.Files;
using LouisAgent.Evals.Contracts.Runs;
using LouisAgent.Evals.Contracts.Runs.Json;
using LouisAgent.Web.Evals.Public.Checks;
using LouisAgent.Web.Evals.Public.Runs;
using Microsoft.Extensions.FileProviders;

namespace LouisAgent.SiteFramework.Tests.Evals;

/// <summary>
/// The framework Orbi's run the site publishes at <c>/evals</c> is a whole finished run of its eval, with its note,
/// and holds nothing the check keeps back, so a file a stranger shouldn't read can't be committed green.
/// </summary>
public class PublishedFrameworkRunTests
{
    /// <summary>The eval whose run the site publishes.</summary>
    private const string Eval = "framework";

    /// <summary>The site's own files, as the host serves them.</summary>
    private static readonly string WebRoot =
        Path.Combine(TestPaths.RepoRoot, "src/site/LouisAgent.SiteFramework/wwwroot");

    /// <summary>The site's reader of its published run, over its own files.</summary>
    private static readonly PublishedRun Reader = new(new WebRootFiles(new PhysicalFileProvider(WebRoot)), Eval);

    /// <summary>One of the published files, read with the run's own options.</summary>
    private static T Read<T>(string path)
    {
        string published = Path.Combine(WebRoot, path);
        Assert.That(File.Exists(published), Is.True, $"the site publishes {path}");

        using var file = File.OpenRead(published);
        return JsonSerializer.Deserialize<T>(file, RunJson.Options)!;
    }

    /// <summary>The file reads as a finished run of the framework Orbi's eval.</summary>
    [Test]
    public void TheRun_ReadsAsAFinishedRunOfTheFrameworkOrbi()
    {
        var run = Read<EvalRun>(Reader.RunPath);

        Assert.Multiple(() =>
        {
            Assert.That(run.Eval, Is.EqualTo(Eval));
            Assert.That(run.Status, Is.EqualTo(RunStatus.Finished));
            Assert.That(run.Conversations, Is.Not.Empty);
        });
    }

    /// <summary>Every field of the run passes the check before it is published.</summary>
    [Test]
    public void TheRun_HoldsNothingTheCheckKeepsBack()
    {
        var run = Read<EvalRun>(Reader.RunPath);

        Assert.That(PublishedRunCheck.FindProblems(run), Is.Empty);
    }

    /// <summary>The note says the commit the run was made on and why it was picked.</summary>
    [Test]
    public void TheNote_SaysTheCommitAndWhy()
    {
        var note = Read<PublishedRunNote>(Reader.NotePath);

        Assert.Multiple(() =>
        {
            Assert.That(note.Commit, Is.Not.Empty);
            Assert.That(note.Why, Is.Not.Empty);
        });
    }

    /// <summary>
    /// The note passes the check too, and its why is a visitor's words, with no colon and no semicolon in them.
    /// </summary>
    [Test]
    public void TheNote_HoldsNothingTheCheckKeepsBack()
    {
        var note = Read<PublishedRunNote>(Reader.NotePath);

        Assert.Multiple(() =>
        {
            Assert.That(PublishedRunCheck.FindProblems(note), Is.Empty);
            Assert.That(note.Why, Does.Not.Contain(':').And.Not.Contain(';'));
        });
    }

    /// <summary>The site's reader finds the run and its note where the page asks for them.</summary>
    [Test]
    public async Task TheSitesReader_FindsTheRunAndItsNote()
    {
        var read = await Reader.ReadAsync();

        Assert.Multiple(() =>
        {
            Assert.That(read.Outcome, Is.EqualTo(PublishedRunOutcome.Found));
            Assert.That(read.Note, Is.Not.Null);
        });
    }
}
