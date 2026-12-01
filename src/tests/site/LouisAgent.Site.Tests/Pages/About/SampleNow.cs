using System.Net;
using System.Net.Http.Json;
using LouisAgent.Web.Now;
using LouisAgent.Web.Now.Phases;

namespace LouisAgent.Site.Tests.Pages.About;

/// <summary>
/// A now report as the site's host reads it, and a host that serves it, or refuses as it does when GitHub was never
/// read, so the /now page is drawn with no network.
/// </summary>
public static class SampleNow
{
    /// <summary>The site's address, as the browser's client has it.</summary>
    private static readonly Uri Site = new("http://localhost/");

    /// <summary>Where the page asks for the report.</summary>
    public const string Route = "/v1/site/now";

    /// <summary>When the sample was read from GitHub.</summary>
    public static readonly DateTimeOffset ReadAt = new(2026, 11, 22, 12, 10, 0, TimeSpan.Zero);

    /// <summary>Four busy pieces, two days of what shipped, and one milestone.</summary>
    public static readonly NowReport Report = new(
        ReadAt,
        [
            new BusyItem("F169", "The framework's site, as the design review picked it", new DateOnly(2026, 11, 22),
                7, 7, WorkPhase.Now),
            new BusyItem("F151", "Two themes a visitor picks between", new DateOnly(2026, 11, 20), 5, 8, WorkPhase.Now),
            new BusyItem("CL68", "Agents and their subagents", new DateOnly(2026, 11, 22), 1, 3, WorkPhase.Cleanups),
            new BusyItem("F171", "The bill checker", new DateOnly(2026, 11, 22), 0, 0, WorkPhase.Now),
            new BusyItem("FX61", "A slow page found and fixed", new DateOnly(2026, 11, 20), 0, 0, WorkPhase.Fixes)
        ],
        [
            new ShippedDay(new DateOnly(2026, 11, 22), [new ShippedItem("F169.4", "Flat has no depth")], 5),
            new ShippedDay(new DateOnly(2026, 11, 21),
                [new ShippedItem("F167", "Every project named for its namespace")], 1)
        ],
        [new Milestone(2, "Agents that build things", "Around 2027-01-25")])
    {
        CurrentMilestone = new Milestone(1, "The engine and the API", "Around 2026-12-21")
    };

    /// <summary>The site's host answering the report, written as its route writes it.</summary>
    public static StubHandler Serving() =>
        new(request => request.RequestUri!.AbsolutePath == Route
            ? new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = JsonContent.Create(Report, options: NowJson.Options)
            }
            : new HttpResponseMessage(HttpStatusCode.NotFound));

    /// <summary>
    /// The site's host refusing with a 503, as it does while GitHub has never been read. The page reads only that it
    /// was refused, so the error's body is left out.
    /// </summary>
    public static StubHandler Refusing() => new(_ => new HttpResponseMessage(HttpStatusCode.ServiceUnavailable));

    /// <summary>The browser's client, on the site's address, asking through this handler.</summary>
    public static HttpClient Browser(StubHandler handler) => new(handler) { BaseAddress = Site };
}
