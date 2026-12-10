using System.Net;
using System.Text;
using System.Text.Json;
using System.Web;
using LouisAgent.SiteNow;
using LouisAgent.SiteNow.Reading.Notion;
using Microsoft.Extensions.Logging.Abstractions;

namespace LouisAgent.SiteNow.Tests.Reading.Notion;

public class NotionRepoTests
{
    /// <summary>
    /// Notion's query sends only each page's title unless the request names the properties it wants, so every page of
    /// the query names each property the report is built from.
    /// </summary>
    [Test]
    public async Task ReadAsync_NamesEveryPropertyItReads()
    {
        string[] read =
        [
            "Name", "Public on /now", "Kind", "Milestone number", "Status", "Expected", "Roadmap references",
            "Work ID", "Phase detail", "Fix details", "Children planned", "Phase", "Completed on"
        ];
        var handler = new NotionHandler(Response(Page([], true, "next-page")), Response(Page()));
        var repo = Repository(handler);

        await repo.ReadAsync(CancellationToken.None);

        var named = handler.Requests
            .Select(request => HttpUtility.ParseQueryString(request.Address!.Query).GetValues("filter_properties") ?? [])
            .ToArray();
        Assert.Multiple(() =>
        {
            Assert.That(named, Has.Length.EqualTo(2));
            Assert.That(named, Has.All.EquivalentTo(read));
        });
    }

    [Test]
    public async Task ReadAsync_UsesTheReadOnlyConnectionAndFollowsEveryCursor()
    {
        var handler = new NotionHandler(
            Response(Page([Work("F10", "Feature", "Not started", "Now", "F10 · The parent with two children", 1, children: 2)],
                true, "next-page")),
            Response(Page(
                Work("F10.1", "Feature", "Done", "", "F10.1 · First child", 2, "2026-12-09"),
                Milestone(1, "The engine", "F10.1, F10.2", "Around 2026-12-21"))));
        using var client = new HttpClient(handler);
        var options = new NowOptions
        {
            NotionApiToken = "ntn_test_token",
            TasksDataSourceId = "432c96bc-6641-8076-87b2-000b56bcd16a"
        };
        var repo = new NotionRepo(client, options);

        var copy = await repo.ReadAsync(CancellationToken.None);
        var report = copy.ToReport([], new DateTimeOffset(2026, 12, 10, 12, 0, 0, TimeSpan.Zero));

        Assert.Multiple(() =>
        {
            Assert.That(handler.Requests, Has.Count.EqualTo(2));
            Assert.That(handler.Requests[0].Version, Is.EqualTo("2026-12-01"));
            Assert.That(handler.Requests[0].Authorization, Is.EqualTo("Bearer ntn_test_token"));
            Assert.That(handler.Requests[0].Body, Does.Contain("\"page_size\":100"));
            Assert.That(handler.Requests[1].Body, Does.Contain("\"start_cursor\":\"next-page\""));
            Assert.That(report.CurrentMilestone?.Number, Is.EqualTo(1));
            Assert.That(report.Busy.Select(item => item.Id), Is.EqualTo(new[] { "F10" }));
            Assert.That(report.Busy[0].PartsIn, Is.EqualTo(1));
            Assert.That(report.Busy[0].PartsPlanned, Is.EqualTo(2));
            Assert.That(report.Shipped.Single().Items.Single().Id, Is.EqualTo("F10.1"));
            Assert.That(report.Milestones, Is.Empty);
        });
    }

    [Test]
    public async Task ReadAsync_RejectsAnUnsetRuntimeCredentialBeforeSendingARequest()
    {
        var handler = new NotionHandler(Response(Page([])));
        using var client = new HttpClient(handler);
        var repo = new NotionRepo(client, NowOptions.Unset);

        Assert.ThrowsAsync<InvalidOperationException>(async () => await repo.ReadAsync(CancellationToken.None));
        Assert.That(handler.Requests, Is.Empty);
    }

    [Test]
    public async Task ToReport_UsesPublishedWork_AndFindsTheInProgressMilestone()
    {
        var handler = new NotionHandler(Response(Page(
            Work("F10", "Feature", "In progress", "Now", "F10 · Public work", 1),
            Work("F11", "Feature", "In progress", "Now", "F11 · Private work", 2, visibility: "Private"),
            Work("F12", "Feature", "Cancelled", "Now", "F12 · Cancelled work", 3),
            Milestone(1, "First", "F10", "", status: "Done"),
            Milestone(2, "Second", "F10, F11, F12", "", status: "In progress"),
            Milestone(3, "Third", "", "", status: "Not started"))));
        using var client = new HttpClient(handler);
        var repo = new NotionRepo(client, new NowOptions
        {
            NotionApiToken = "ntn_test_token",
            TasksDataSourceId = "432c96bc-6641-8076-87b2-000b56bcd16a"
        });

        var copy = await repo.ReadAsync(CancellationToken.None);
        var report = copy.ToReport([], new DateTimeOffset(2026, 12, 10, 12, 0, 0, TimeSpan.Zero));

        Assert.Multiple(() =>
        {
            Assert.That(report.CurrentMilestone?.Number, Is.EqualTo(2));
            Assert.That(report.Busy.Select(item => item.Id), Is.EqualTo(new[] { "F10" }));
            Assert.That(report.Milestones.Select(item => item.Number), Is.EqualTo(new[] { 3 }));
            Assert.That(report.Busy.Select(item => item.Id), Does.Not.Contain("F11"));
            Assert.That(report.Busy.Select(item => item.Id), Does.Not.Contain("F12"));
        });
    }

    [Test]
    public async Task ReadAsync_IncludesShortProgressAndFixDetailsForThePublicBoard()
    {
        var handler = new NotionHandler(Response(Page(
            Work("F10", "Feature", "In progress", "Now", "F10 · Public work", 1, children: 2,
                phaseDetail: "Now, before F11; F10.1 next"),
            Work("FX305", "Fix", "Done", "", "FX305 · Better wording", 2, "2026-12-09",
                fixDetails: "Area: site. Symptom: Copy was old. Cause: Wording was old; 28 packages ship. Tests: passed."),
            Milestone(1, "Current", "F10", ""))));
        var repo = Repository(handler);

        var copy = await repo.ReadAsync(CancellationToken.None);
        var report = copy.ToReport([], new DateTimeOffset(2026, 12, 10, 12, 0, 0, TimeSpan.Zero));

        Assert.Multiple(() =>
        {
            Assert.That(report.Busy.Single().Detail, Is.EqualTo("before F11. F10.1 next"));
            Assert.That(report.Shipped.Single().Items.Single().Detail,
                Is.EqualTo("Wording was old. 28 packages ship."));
            Assert.That(report.Shipped.Single().Items.Single().IsFix, Is.True);
            Assert.That(report.Shipped.Single().Fixes, Is.EqualTo(1));
        });
    }

    [Test]
    public async Task ReadAsync_CauseDetailsStopBeforeTheFollowingFixSection()
    {
        const string details = "Symptom: A leak. Cause: The parser crossed fields. " +
                               "Fix: Keep the fix private. Tests: passed.";
        var fix = Work("FX306", "Fix", "Done", "", "FX306 · Safe detail", 1, "2026-12-09", fixDetails: details);
        var handler = new NotionHandler(Response(Page(fix)));

        var copy = await Repository(handler).ReadAsync(CancellationToken.None);
        var report = copy.ToReport([], new DateTimeOffset(2026, 12, 10, 12, 0, 0, TimeSpan.Zero));

        Assert.That(report.Shipped.Single().Items.Single().Detail, Is.EqualTo("The parser crossed fields."));
    }

    [Test]
    public async Task ReadAsync_RejectsAnotherPageWithoutItsCursor()
    {
        var handler = new NotionHandler(Response(Page([], true, null)));
        var repo = Repository(handler);

        var failure = Assert.ThrowsAsync<InvalidDataException>(async () =>
            await repo.ReadAsync(CancellationToken.None));

        Assert.That(failure!.Message, Does.Contain("without a cursor"));
    }

    [Test]
    public async Task ReadAsync_RejectsAResponseWithoutResults()
    {
        var handler = new NotionHandler(Response("{}"));
        var repo = Repository(handler);

        var failure = Assert.ThrowsAsync<InvalidDataException>(async () =>
            await repo.ReadAsync(CancellationToken.None));

        Assert.That(failure!.Message, Does.Contain("no results array"));
    }

    [Test]
    public async Task ReadAsync_RejectsMalformedJson()
    {
        var handler = new NotionHandler(Response("{"));
        var repo = Repository(handler);

        Assert.CatchAsync<JsonException>(async () => await repo.ReadAsync(CancellationToken.None));
    }

    [Test]
    public async Task ReadAsync_RetriesRateLimitsAfterRetryAfter()
    {
        var handler = new NotionHandler(Limited(TimeSpan.Zero), Response(Page([])));
        var repo = Repository(handler);

        await repo.ReadAsync(CancellationToken.None);

        Assert.That(handler.Requests, Has.Count.EqualTo(2));
    }

    [Test]
    public async Task ReadAsync_StopsAfterTheRetryLimit()
    {
        var handler = new NotionHandler(Limited(TimeSpan.Zero), Limited(TimeSpan.Zero),
            Limited(TimeSpan.Zero), Limited(TimeSpan.Zero));
        var repo = Repository(handler);

        Assert.ThrowsAsync<NotionLimitedException>(async () => await repo.ReadAsync(CancellationToken.None));

        Assert.That(handler.Requests, Has.Count.EqualTo(4));
    }

    [Test]
    public async Task ReadAsync_DoesNotRetryWhenNotionBlocksTheConnection()
    {
        var blocked = Response(
            "{\"code\":\"rate_limited\",\"additional_data\":{\"rate_limit_reason\":\"public_api_request_blocked\"}}",
            HttpStatusCode.TooManyRequests);
        blocked.Headers.RetryAfter = new System.Net.Http.Headers.RetryConditionHeaderValue(TimeSpan.Zero);
        var handler = new NotionHandler(blocked);
        var repo = Repository(handler);

        Assert.ThrowsAsync<HttpRequestException>(async () => await repo.ReadAsync(CancellationToken.None));

        Assert.That(handler.Requests, Has.Count.EqualTo(1));
    }

    [Test]
    public async Task ReadAsync_RetriesA429RateLimitReasonThatIsNotConnectionBlocked()
    {
        var limited = Response(
            "{\"code\":\"rate_limited\",\"additional_data\":{\"rate_limit_reason\":\"rate_limited\"}}",
            HttpStatusCode.TooManyRequests);
        limited.Headers.RetryAfter = new System.Net.Http.Headers.RetryConditionHeaderValue(TimeSpan.Zero);
        var handler = new NotionHandler(limited, Response(Page([])));

        await Repository(handler).ReadAsync(CancellationToken.None);

        Assert.That(handler.Requests, Has.Count.EqualTo(2));
    }

    [Test]
    public async Task ReadAsync_RetriesNotion529ServerErrors()
    {
        var unavailable = Response("{\"code\":\"internal_server_error\"}", (HttpStatusCode)529);
        var handler = new NotionHandler(unavailable, Response(Page([])));

        await Repository(handler).ReadAsync(CancellationToken.None);

        Assert.That(handler.Requests, Has.Count.EqualTo(2));
    }

    [Test]
    public async Task ReadAsync_CancellationStopsARetryWait()
    {
        var handler = new NotionHandler(Limited(TimeSpan.FromSeconds(30)));
        var repo = Repository(handler);
        using var cancellation = new CancellationTokenSource();

        var reading = repo.ReadAsync(cancellation.Token);
        await handler.FirstRequest.Task;
        await cancellation.CancelAsync();

        Assert.CatchAsync<OperationCanceledException>(async () => await reading);
    }

    private static HttpResponseMessage Response(string json) =>
        new(HttpStatusCode.OK) { Content = new StringContent(json, Encoding.UTF8, "application/json") };

    private static HttpResponseMessage Response(string json, HttpStatusCode status) =>
        new(status) { Content = new StringContent(json, Encoding.UTF8, "application/json") };

    private static HttpResponseMessage Limited(TimeSpan retryAfter)
    {
        var response = new HttpResponseMessage(HttpStatusCode.TooManyRequests);
        response.Headers.RetryAfter = new System.Net.Http.Headers.RetryConditionHeaderValue(retryAfter);
        return response;
    }

    private static NotionRepo Repository(NotionHandler handler) =>
        new(new HttpClient(handler), new NowOptions
        {
            NotionApiToken = "ntn_test_token",
            TasksDataSourceId = "432c96bc-6641-8076-87b2-000b56bcd16a"
        });

    private static string Page(params string[] pages) => Page(pages, false, null);

    private static string Page(string[] pages, bool hasMore, string? cursor) =>
        "{\"results\":[" + string.Join(",", pages) + "],\"has_more\":" +
        (hasMore ? "true" : "false") + ",\"next_cursor\":" + JsonSerializer.Serialize(cursor) + "}";

    private static string Work(string id, string kind, string status, string phase, string name, int sort,
        string? completed = null, int children = 0, string visibility = "Public", string phaseDetail = "",
        string fixDetails = "")
    {
        var properties = new Dictionary<string, object?>
        {
            ["Name"] = new { title = new[] { new { plain_text = name } } },
            ["Work ID"] = new { rich_text = new[] { new { plain_text = id } } },
            ["Kind"] = new { select = new { name = kind } },
            ["Status"] = new { status = new { name = status } },
            ["Public on /now"] = new { select = new { name = visibility } },
            ["Phase detail"] = new
            {
                rich_text = phaseDetail.Length == 0
                    ? Array.Empty<object>()
                    : new object[] { new { plain_text = phaseDetail } }
            },
            ["Fix details"] = new
            {
                rich_text = fixDetails.Length == 0
                    ? Array.Empty<object>()
                    : new object[] { new { plain_text = fixDetails } }
            },
            ["Phase"] = new { select = phase.Length == 0 ? null : new { name = phase } },
            ["Completed on"] = new { date = completed is null ? null : new { start = completed } },
            ["Sort order"] = new { number = sort },
            ["Children planned"] = new { number = children },
            ["Milestone number"] = new { number = (int?)null },
            ["Expected"] = new { rich_text = Array.Empty<object>() },
            ["Roadmap references"] = new { rich_text = Array.Empty<object>() },
            ["Children"] = new { relation = Array.Empty<object>() },
            ["Milestones"] = new { relation = Array.Empty<object>() }
        };
        return JsonSerializer.Serialize(new { @object = "page", id = "page-" + id.Replace(".", "-"), properties });
    }

    private static string Milestone(int number, string name, string references, string expected,
        string status = "In progress", string visibility = "Public")
    {
        var properties = new Dictionary<string, object?>
        {
            ["Name"] = new { title = new[] { new { plain_text = $"Milestone {number} · {name}" } } },
            ["Work ID"] = new { rich_text = new[] { new { plain_text = $"M{number}" } } },
            ["Kind"] = new { select = new { name = "Milestone" } },
            ["Status"] = new { status = new { name = status } },
            ["Public on /now"] = new { select = new { name = visibility } },
            ["Phase"] = new { select = new { name = "Now" } },
            ["Milestone number"] = new { number },
            ["Expected"] = new { rich_text = new[] { new { plain_text = expected } } },
            ["Roadmap references"] = new { rich_text = new[] { new { plain_text = references } } },
            ["Sort order"] = new { number }
        };
        return JsonSerializer.Serialize(new { @object = "page", id = $"milestone-{number}", properties });
    }

    private sealed class NotionHandler(params HttpResponseMessage[] responses) : HttpMessageHandler
    {
        private readonly Queue<HttpResponseMessage> _responses = new(responses);

        public List<(string? Version, string? Authorization, string Body, Uri? Address)> Requests { get; } = [];
        public TaskCompletionSource FirstRequest { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            var body = await request.Content!.ReadAsStringAsync(cancellationToken);
            Requests.Add((request.Headers.TryGetValues("Notion-Version", out var versions) ? versions.Single() : null,
                request.Headers.Authorization?.ToString(), body, request.RequestUri));
            FirstRequest.TrySetResult();
            return _responses.Dequeue();
        }
    }
}
