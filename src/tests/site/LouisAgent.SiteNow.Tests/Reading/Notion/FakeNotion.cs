using System.Net;
using System.Text;
using System.Text.Json;
using LouisAgent.Testing;

namespace LouisAgent.SiteNow.Tests.Reading.Notion;

/// <summary>A fake Notion Tasks data source with one open page of work and milestone records.</summary>
internal sealed class FakeNotion
{
    public const string TasksAddress = "https://api.notion.com/v1/data_sources/";

    public FakeNotion() => Handler = new StubHandler(Answer);

    public StubHandler Handler { get; }
    public Func<HttpResponseMessage>? Failure { get; set; }
    public int Rounds => Handler.Requests.Count;
    public HttpClient Client() => new(Handler);

    public static HttpResponseMessage ServerError() => new(HttpStatusCode.InternalServerError);

    private HttpResponseMessage Answer(HttpRequestMessage request)
    {
        if (Failure is not null) return Failure();
        string body = JsonSerializer.Serialize(new
        {
            results = new[]
            {
                Work("F41", "Feature", "In progress", "Now", "F41 · Checked and guarded, two children", 1, children: 2),
                Work("F41.1", "Feature", "Done", "", "F41.1 · First checked step", 2, "2026-11-29"),
                Work("F41.2", "Feature", "Done", "", "F41.2 · Second checked step", 3, "2026-11-29"),
                Work("F42", "Feature", "Not started", "Now", "F42 · Safety and audit", 4),
                Work("F171", "Feature", "Not started", "Now", "F171 · The bill checker, eight children", 5, children: 8),
                Work("FX305", "Fix", "Done", "", "FX305 · Rate limits hold", 6, "2026-11-29"),
                Milestone(1, "The engine and the API", "F41.1, F41.2, F42", "Around 2026-12-21"),
                Milestone(2, "The web and the phone", "F171.6", "Early January 2027")
            },
            has_more = false,
            next_cursor = (string?)null
        });
        return new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(body, Encoding.UTF8, "application/json")
        };
    }

    private static object Work(string id, string kind, string status, string phase, string name, int sort,
        string? completed = null, int children = 0)
    {
        var properties = new Dictionary<string, object?>
        {
            ["Name"] = new { title = new[] { new { plain_text = name } } },
            ["Work ID"] = new { rich_text = new[] { new { plain_text = id } } },
            ["Kind"] = new { select = new { name = kind } },
            ["Status"] = new { status = new { name = status } },
            ["Public on /now"] = new { select = new { name = "Public" } },
            ["Phase detail"] = new { rich_text = Array.Empty<object>() },
            ["Fix details"] = new { rich_text = Array.Empty<object>() },
            ["Phase"] = new { select = phase.Length == 0 ? null : new { name = phase } },
            ["Completed on"] = new { date = completed is null ? null : new { start = completed } },
            ["Sort order"] = new { number = sort },
            ["Children planned"] = new { number = children },
            ["Milestone number"] = new { number = (int?)null },
            ["Expected"] = new { rich_text = Array.Empty<object>() },
            ["Roadmap references"] = new { rich_text = Array.Empty<object>() }
        };
        return new { @object = "page", id = "page-" + id.Replace(".", "-"), properties };
    }

    private static object Milestone(int number, string name, string references, string expected)
    {
        var properties = new Dictionary<string, object?>
        {
            ["Name"] = new { title = new[] { new { plain_text = $"Milestone {number} · {name}" } } },
            ["Work ID"] = new { rich_text = new[] { new { plain_text = $"M{number}" } } },
            ["Kind"] = new { select = new { name = "Milestone" } },
            ["Status"] = new { status = new { name = number == 1 ? "In progress" : "Not started" } },
            ["Public on /now"] = new { select = new { name = "Public" } },
            ["Phase"] = new { select = new { name = number == 1 ? "Now" : "Next" } },
            ["Milestone number"] = new { number },
            ["Expected"] = new { rich_text = new[] { new { plain_text = expected } } },
            ["Roadmap references"] = new { rich_text = new[] { new { plain_text = references } } },
            ["Sort order"] = new { number }
        };
        return new { @object = "page", id = $"milestone-{number}", properties };
    }
}
