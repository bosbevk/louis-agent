using System.Net;
using System.Net.Http.Json;
using System.Text;
using LouisAgent.Web.Now;
using LouisAgent.Web.Now.Phases;

namespace LouisAgent.Web.Tests.Controls.Now;

/// <summary>
/// A now report as a site's host reads it, and a host that serves it, refuses as it does when GitHub was never read,
/// or answers with something that isn't a report, so the live board is drawn with no network.
/// </summary>
public static class SampleNow
{
    /// <summary>The site's address, as the browser's client has it.</summary>
    private static readonly Uri Site = new("http://localhost/");

    /// <summary>Where the board asks for the report.</summary>
    public const string Route = "/v1/site/now";

    /// <summary>When the sample was read from GitHub.</summary>
    public static readonly DateTimeOffset ReadAt = new(2026, 11, 22, 12, 10, 0, TimeSpan.Zero);

    /// <summary>Two busy pieces, one day of what shipped, and one milestone.</summary>
    public static readonly NowReport Report = new(
        ReadAt,
        [
            new BusyItem("F169", "The framework's site, as the design review picked it", new DateOnly(2026, 11, 22),
                7, 7, WorkPhase.Now),
            new BusyItem("F171", "The bill checker", new DateOnly(2026, 11, 22), 0, 0, WorkPhase.Now)
        ],
        [new ShippedDay(new DateOnly(2026, 11, 22), [new ShippedItem("F169.4", "Flat has no depth")], 5)],
        [new Milestone(1, "The engine and the API", "Around 2026-12-21")]);

    /// <summary>The site's host answering the report, written as its route writes it.</summary>
    public static StubHandler Serving() =>
        new(request => request.RequestUri!.AbsolutePath == Route
            ? new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = JsonContent.Create(Report, options: NowJson.Options)
            }
            : new HttpResponseMessage(HttpStatusCode.NotFound));

    /// <summary>The site's host refusing with a 503, as it does while GitHub has never been read.</summary>
    public static StubHandler Refusing() => new(_ => new HttpResponseMessage(HttpStatusCode.ServiceUnavailable));

    /// <summary>A host that answers yes with something that isn't a report.</summary>
    public static StubHandler Garbled() =>
        new(_ => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent("not a report", Encoding.UTF8, "application/json")
        });

    /// <summary>The browser's client, on the site's address, asking through this handler.</summary>
    public static HttpClient Browser(StubHandler handler) => new(handler) { BaseAddress = Site };
}
