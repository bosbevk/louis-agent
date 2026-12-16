using System.Net;
using System.Net.Http.Json;
using LouisAgent.SiteNow.Reading.Planning;
using LouisAgent.Testing;

namespace LouisAgent.SiteNow.Tests.Reading.Planning;

/// <summary>Serves a public feed without a connection to GitHub.</summary>
internal sealed class FakePlanning
{
    public FakePlanning() => Handler = new StubHandler(Answer);

    public StubHandler Handler { get; }
    public Func<HttpResponseMessage>? Failure { get; set; }
    public int Rounds => Handler.Requests.Count;
    public HttpClient Client() => new(Handler);

    public static HttpResponseMessage ServerError() => new(HttpStatusCode.InternalServerError);

    private HttpResponseMessage Answer(HttpRequestMessage request)
    {
        if (Failure is not null) return Failure();
        PlanningRow[] rows =
        [
            new("F41", "F41 · Checked and guarded", "In progress", "Feature", Phase: "Now", Children: 2),
            new("F41.1", "First checked step", "Done", "Feature", new DateOnly(2026, 11, 29)),
            new("F41.2", "Second checked step", "Done", "Feature", new DateOnly(2026, 11, 29)),
            new("F42", "Safety and audit", "Not started", "Feature", Phase: "Now"),
            new("F171", "The bill checker", "Not started", "Feature", Children: 8),
            new("FX305", "Rate limits hold", "Done", "Fix", new DateOnly(2026, 11, 29)),
            new("M1", "Milestone 1 · The engine and the API", "In progress", "Milestone",
                Number: 1, Expected: "Around 2026-12-21", References: "F41.1, F41.2, F42"),
            new("M2", "The web and the phone", "Not started", "Milestone",
                Number: 2, Expected: "Early January 2027", References: "F171.6",
                Detail: "Apps for the web and the phone")
        ];
        return new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = JsonContent.Create(rows, options: new System.Text.Json.JsonSerializerOptions())
        };
    }
}
