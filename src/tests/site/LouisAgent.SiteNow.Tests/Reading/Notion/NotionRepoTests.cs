using System.Net;
using System.Text;
using System.Text.Json;
using LouisAgent.SiteNow;
using LouisAgent.SiteNow.Reading.Notion;
using Microsoft.Extensions.Logging.Abstractions;

namespace LouisAgent.SiteNow.Tests.Reading.Notion;

public class NotionRepoTests
{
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

    private static HttpResponseMessage Response(string json) =>
        new(HttpStatusCode.OK) { Content = new StringContent(json, Encoding.UTF8, "application/json") };

    private static string Page(params string[] pages) => Page(pages, false, null);

    private static string Page(string[] pages, bool hasMore, string? cursor) =>
        "{\"results\":[" + string.Join(",", pages) + "],\"has_more\":" +
        (hasMore ? "true" : "false") + ",\"next_cursor\":" + JsonSerializer.Serialize(cursor) + "}";

    private static string Work(string id, string kind, string status, string phase, string name, int sort,
        string? completed = null, int children = 0)
    {
        var properties = new Dictionary<string, object?>
        {
            ["Name"] = new { title = new[] { new { plain_text = name } } },
            ["Work ID"] = new { rich_text = new[] { new { plain_text = id } } },
            ["Kind"] = new { select = new { name = kind } },
            ["Status"] = new { status = new { name = status } },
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

    private static string Milestone(int number, string name, string references, string expected)
    {
        var properties = new Dictionary<string, object?>
        {
            ["Name"] = new { title = new[] { new { plain_text = $"Milestone {number} · {name}" } } },
            ["Work ID"] = new { rich_text = new[] { new { plain_text = $"M{number}" } } },
            ["Kind"] = new { select = new { name = "Milestone" } },
            ["Status"] = new { status = new { name = "In progress" } },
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

        public List<(string? Version, string? Authorization, string Body)> Requests { get; } = [];

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            var body = await request.Content!.ReadAsStringAsync(cancellationToken);
            Requests.Add((request.Headers.TryGetValues("Notion-Version", out var versions) ? versions.Single() : null,
                request.Headers.Authorization?.ToString(), body));
            return _responses.Dequeue();
        }
    }
}
