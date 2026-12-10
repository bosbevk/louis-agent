using System.Net;
using System.Text.Json;
using LouisAgent.Api.Config.Settings;
using LouisAgent.Api.Site;
using LouisAgent.Evals.Contracts.Grading;
using LouisAgent.Evals.Contracts.Runs;
using LouisAgent.Evals.Contracts.Runs.Json;
using LouisAgent.Evals.Contracts.Runs.Models;
using LouisAgent.Evals.Contracts.Transcripts;
using LouisAgent.Web.Components.Areas;
using LouisAgent.Web.Evals.Public;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;

namespace LouisAgent.Api.Tests.Site.Files;

/// <summary>
/// A site that publishes a run with its own files has it on its Evals page as the host serves it, to a search engine
/// and on a conversation's deep link too, and the file itself answers as JSON.
/// </summary>
public class SiteFilesOnTheHostTests
{
    private const string Index =
        "<!DOCTYPE html><html><head><title>Site</title><meta name=\"description\" content=\"The site.\" /></head>" +
        "<body><div id=\"app\"><div>Loading</div></div>" +
        "<script src=\"_framework/blazor.webassembly.js\"></script></body></html>";

    private const string Conversation = "asks-for-a-quote";

    /// <summary>The site, by its name and what it calls the Evals page.</summary>
    private static readonly PublicEvalsSite Site = new("a-test-site", "A test page");

    private static readonly DateTimeOffset Started = new(2026, 12, 9, 6, 36, 33, TimeSpan.Zero);

    /// <summary>The Evals page answers with the published run in its HTML, under its own title.</summary>
    [Test]
    public async Task TheEvalsPage_HasThePublishedRun()
    {
        var (app, client, root) = await StartAsync();
        await using var _ = app;

        var response = await client.GetAsync("/evals");
        string html = await response.Content.ReadAsStringAsync();

        Assert.Multiple(() =>
        {
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
            Assert.That(response.Content.Headers.ContentType?.MediaType, Is.EqualTo("text/html"));
            Assert.That(html, Does.Contain($"<title>{Site.PageName} · {Site.Name}</title>"));
            Assert.That(html, Does.Contain(Conversation));
        });
        Directory.Delete(root, recursive: true);
    }

    /// <summary>A conversation's deep link, and a repeat's, answers with the run in its page too.</summary>
    [TestCase("")]
    [TestCase("/1")]
    public async Task AConversationsDeepLink_HasTheRun(string repeat)
    {
        var (app, client, root) = await StartAsync();
        await using var _ = app;

        var response = await client.GetAsync($"/evals/run/{Conversation}{repeat}");

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        Assert.That(await response.Content.ReadAsStringAsync(), Does.Contain(Conversation));
        Directory.Delete(root, recursive: true);
    }

    /// <summary>The published file answers as JSON, as the browser asks for it.</summary>
    [Test]
    public async Task ThePublishedFile_AnswersAsJson()
    {
        var (app, client, root) = await StartAsync();
        await using var _ = app;

        var response = await client.GetAsync("/evals/sample.json");

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        Assert.That(response.Content.Headers.ContentType?.MediaType, Is.EqualTo("application/json"));
        Directory.Delete(root, recursive: true);
    }

    /// <summary>
    /// A test server whose web root holds the site's index.html and a published run of the sample eval, serving its
    /// files and its pages, with the public evals among its areas.
    /// </summary>
    private static async Task<(WebApplication App, HttpClient Client, string Root)> StartAsync()
    {
        // The web root, with the shell and the published run, written as a run is written.
        string root = Path.Combine(Path.GetTempPath(), $"site-files-{Guid.NewGuid():N}");
        Directory.CreateDirectory(Path.Combine(root, "evals"));
        await File.WriteAllTextAsync(Path.Combine(root, "index.html"), Index);
        await File.WriteAllTextAsync(Path.Combine(root, "evals", "sample.json"),
            JsonSerializer.Serialize(Run(), RunJson.Options));

        // A host as a site's program builds it: its files, then its pages with the public evals named.
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { WebRootPath = root });
        builder.WebHost.UseTestServer();
        ApiSettingsBinding.Add(builder.Services);
        var app = builder.Build();
        app.UseStaticFiles();
        app.MapLouisAgentSite(typeof(SiteFilesOnTheHostTests).Assembly,
            services => services.AddSiteAreas(areas => areas.PublicEvals("sample", Site)), new Uri("https://site.test/"));
        await app.StartAsync();

        var client = app.GetTestClient();
        client.BaseAddress = new Uri("https://site.test/");
        return (app, client, root);
    }

    /// <summary>A finished run of one conversation, its one turn met.</summary>
    private static EvalRun Run()
    {
        var model = new ResolvedModel("anthropic", "claude-haiku-5-5", "low");
        var transcript = new TurnTranscript("What does a site cost?", "It starts small.", [], TimeSpan.FromSeconds(4));
        var turn = new TurnRun(transcript, [new Mark("no-error", true, "No error.")],
            [new Mark("Names a price", true, "It does.")], null, null);
        return new EvalRun("20261209-063633-sample", "sample", "sample-agent", model, model, RunKind.Live, 1, Started,
            [new ConversationRun(Conversation, 1, [new RepeatRun(1, [turn])])])
        {
            Status = RunStatus.Finished,
            EndedAt = Started.AddSeconds(20)
        };
    }
}
