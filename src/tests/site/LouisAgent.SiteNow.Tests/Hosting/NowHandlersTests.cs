using System.Text;
using LouisAgent.Api.Contracts;
using LouisAgent.SiteNow.Hosting;
using LouisAgent.Web.Now;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;
using LouisAgent.SiteNow.Reading.Notion;
using LouisAgent.SiteNow.Tests.Reading.Notion;

namespace LouisAgent.SiteNow.Tests.Hosting;

/// <summary>
/// The /now route answers the cache's report, written as the page reads it, and returns a 503 only when neither source
/// can provide a report.
/// </summary>
public class NowHandlersTests
{
    /// <summary>The moment the report is read, the morning the copies were taken.</summary>
    private static readonly DateTimeOffset Start = new(2026, 11, 30, 9, 0, 0, TimeSpan.Zero);

    /// <summary>With a report read, the answer is that report, written with the report's own options.</summary>
    [Test]
    public async Task WithAReport_TheAnswerIsIt_InTheReportsOwnJson()
    {
        using var cache = CacheOver(new FakeGitHub());
        var kept = await cache.ReportAsync(CancellationToken.None);

        var answer = await new NowHandlers(cache).ReportAsync(CancellationToken.None);

        var report = answer.Result as JsonHttpResult<NowReport>;
        Assert.Multiple(() =>
        {
            Assert.That(report?.Value, Is.SameAs(kept));
            Assert.That(report?.StatusCode ?? StatusCodes.Status200OK, Is.EqualTo(StatusCodes.Status200OK));
            Assert.That(report?.JsonSerializerOptions, Is.SameAs(NowJson.Options));
        });
    }

    /// <summary>
    /// The answer's body is the report as the page reads it: names in camelCase, the time it was read in UTC, and each
    /// day as the day alone.
    /// </summary>
    [Test]
    public async Task TheAnswersBody_IsTheReportAsThePageReadsIt()
    {
        using var cache = CacheOver(new FakeGitHub());

        var answer = await new NowHandlers(cache).ReportAsync(CancellationToken.None);
        string body = await BodyOf(answer.Result);

        Assert.Multiple(() =>
        {
            Assert.That(body, Does.Contain("\"readAt\":\"2026-11-30T09:00:00+00:00\""));
            Assert.That(body, Does.Match("\"day\":\"\\d{4}-\\d{2}-\\d{2}\""));
            Assert.That(body, Does.Contain("\"busy\":[").And.Contain("\"milestones\":["));
        });
    }

    /// <summary>GitHub alone failing still returns the Notion report with its missing-activity flag.</summary>
    [Test]
    public async Task WithOnlyGitHubDown_TheAnswerIsTheNotionReport()
    {
        using var cache = CacheOver(new FakeGitHub { Failure = FakeGitHub.ServerError });

        var answer = await new NowHandlers(cache).ReportAsync(CancellationToken.None);

        var report = answer.Result as JsonHttpResult<NowReport>;
        Assert.Multiple(() =>
        {
            Assert.That(report?.Value, Is.Not.Null);
            Assert.That(report?.Value?.GitHubActivityAvailable, Is.False);
        });
    }

    /// <summary>With no report ever read and Notion down too, the answer is a 503 and no report.</summary>
    [Test]
    public async Task WithBothSourcesDown_TheAnswerIsA503()
    {
        using var cache = CacheOver(new FakeGitHub { Failure = FakeGitHub.ServerError },
            new FakeNotion { Failure = FakeNotion.ServerError });

        var answer = await new NowHandlers(cache).ReportAsync(CancellationToken.None);

        var error = answer.Result as JsonHttpResult<ApiError>;
        Assert.Multiple(() =>
        {
            Assert.That(error?.StatusCode, Is.EqualTo(StatusCodes.Status503ServiceUnavailable));
            Assert.That(error?.Value?.Error.Message, Is.Not.Empty);
        });
    }

    /// <summary>A cache over this fake GitHub, at a fixed time.</summary>
    private static NowCache CacheOver(FakeGitHub gitHub, FakeNotion? notion = null)
    {
        var options = new NowOptions
        {
            NotionApiToken = "test-token",
            TasksDataSourceId = "432c96bc-6641-8076-87b2-000b56bcd16a"
        };
        var notionRepo = new NotionRepo((notion ?? new FakeNotion()).Client(), options);
        return new NowCache(new GitHubRepo(gitHub.Client(), NullLogger<GitHubRepo>.Instance), notionRepo,
            new FakeTimeProvider(Start), NullLogger<NowCache>.Instance);
    }

    /// <summary>What an answer writes to the response, as a host would send it.</summary>
    private static async Task<string> BodyOf(IResult answer)
    {
        // A response with a body to read back, and the logging a result asks the request's services for.
        var context = new DefaultHttpContext
        {
            RequestServices = new ServiceCollection().AddLogging().BuildServiceProvider()
        };
        using var body = new MemoryStream();
        context.Response.Body = body;

        await answer.ExecuteAsync(context);
        return Encoding.UTF8.GetString(body.ToArray());
    }
}
